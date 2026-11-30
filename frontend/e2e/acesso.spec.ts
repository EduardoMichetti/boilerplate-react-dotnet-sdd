import type { Page } from '@playwright/test';
import {
    ambiente,
    entrar,
    entrarAteContexto,
    expect,
    reiniciarAtiva,
    reiniciarInativa,
    test,
    verificarAxe,
} from './support/fixtures';

/** Jornadas de acesso (T212; ui.md §1–§3, §5–§6; quickstart §9 — caminho do SC-001). */

const TRACE_ID = '00-0af7651916cd43dd8448eb211c80319c-b7ad6b7169203331-01';

function problema(status: number, code: string) {
    return {
        status,
        contentType: 'application/problem+json',
        body: JSON.stringify({ title: 'Falha simulada', status, code, traceId: TRACE_ID }),
    };
}

async function esperarEntrada(pagina: Page): Promise<void> {
    await expect(pagina).toHaveURL(/\/entrar$/);
    await expect(pagina.getByRole('heading', { name: 'Entrar', level: 1 })).toBeVisible();
}

test('caminho do SC-001: "/" → entrada com a empresa → contexto dentro da casca', async ({
    page,
}) => {
    const { nomeEmpresa, contas } = ambiente();

    await page.goto('/');
    await esperarEntrada(page);
    await expect(page.getByText(nomeEmpresa, { exact: true })).toBeVisible();
    await expect(page.getByRole('banner')).toHaveCount(0);
    await verificarAxe(page, 'entrada');

    await entrar(page, contas.a);
    await expect(page).toHaveURL(/\/contexto$/);

    const conteudo = page.getByRole('main');
    await expect(conteudo.getByRole('heading', { name: 'Meu acesso', level: 1 })).toBeVisible();
    await expect(conteudo.getByText(`${contas.a.nome} (${contas.a.email})`)).toBeVisible();
    await expect(conteudo.getByText(nomeEmpresa, { exact: true })).toBeVisible();
    await expect(conteudo).toContainText(
        /Sessão válida até (\d{2}\/\d{2} às )?\d{2}:\d{2}, ou após 30 min sem uso\./,
    );
    await expect(conteudo.getByRole('listitem')).toHaveText([
        'Consultar o próprio contexto de acesso — foundation.context.read',
    ]);

    // Dentro da casca: cabeçalho com empresa e usuário, navegação só com "Meu acesso".
    const cabecalho = page.getByRole('banner');
    await expect(cabecalho.getByText(nomeEmpresa, { exact: true })).toBeVisible();
    await expect(cabecalho.getByText(contas.a.nome, { exact: true })).toBeVisible();
    await expect(cabecalho.getByRole('button', { name: 'Sair' })).toBeVisible();

    // SC-004: nenhuma tela, menu ou texto anuncia módulos.
    const navegacao = page.getByRole('navigation', { name: 'Principal' });
    await expect(navegacao.getByRole('link')).toHaveText(['Meu acesso']);
    await expect(page.locator('body')).not.toContainText(/m[óo]dulo/i);

    await verificarAxe(page, 'contexto');
});

test('sem permissão de contexto: aviso dentro da casca, só Sair', async ({ page }) => {
    const { nomeEmpresa, contas } = ambiente();

    await page.goto('/entrar');
    await entrar(page, contas.sem);
    await expect(page).toHaveURL(/\/contexto$/);

    const conteudo = page.getByRole('main');
    await expect(
        conteudo.getByText('Sua conta não tem permissão para ver o contexto de acesso.'),
    ).toBeVisible();
    await expect(conteudo.getByText(`${contas.sem.nome} (${contas.sem.email})`)).toBeVisible();
    await expect(conteudo.getByText(nomeEmpresa, { exact: true })).toBeVisible();
    await expect(conteudo.getByRole('listitem')).toHaveCount(0);
    await expect(page.getByRole('banner').getByRole('button', { name: 'Sair' })).toBeVisible();
    await verificarAxe(page, 'sem permissão de contexto');
});

test('sair pelo botão do cabeçalho: 204 e volta à entrada', async ({ page }) => {
    await entrarAteContexto(page, ambiente().contas.a);

    const saida = page.waitForResponse(
        (resposta) =>
            resposta.request().method() === 'DELETE' &&
            new URL(resposta.url()).pathname === '/api/v1/sessions/current',
    );
    await page.getByRole('banner').getByRole('button', { name: 'Sair' }).click();
    expect((await saida).status()).toBe(204);
    await esperarEntrada(page);

    // A sessão acabou de fato: o deep link volta à entrada.
    await page.goto('/contexto');
    await esperarEntrada(page);
});

test('falha ao sair: referência e "Tentar sair novamente", tela preservada', async ({ page }) => {
    await entrarAteContexto(page, ambiente().contas.a);

    await page.route('**/api/v1/sessions/current', (rota) =>
        rota.fulfill(problema(503, 'DEPENDENCY_UNAVAILABLE')),
    );
    await page.getByRole('banner').getByRole('button', { name: 'Sair' }).click();

    const alerta = page.getByRole('main').getByRole('alert');
    await expect(alerta).toContainText(TRACE_ID);
    await expect(alerta.getByRole('button', { name: 'Tentar sair novamente' })).toBeVisible();
    await expect(page.getByRole('main').getByRole('heading', { name: 'Meu acesso' })).toBeVisible();
    await expect(page).toHaveURL(/\/contexto$/);
    await verificarAxe(page, 'falha ao sair');

    await page.unroute('**/api/v1/sessions/current');
    await alerta.getByRole('button', { name: 'Tentar sair novamente' }).click();
    await esperarEntrada(page);
});

test('empresa indisponível após reinício inativa: casca sem navegação, só Sair', async ({
    page,
}) => {
    const { nomeEmpresa, contas } = ambiente();
    await entrarAteContexto(page, contas.a);

    reiniciarInativa();
    try {
        await page.reload();
        const conteudo = page.getByRole('main');
        await expect(conteudo.getByText('Empresa indisponível no momento.')).toBeVisible();
        await expect(
            page.getByRole('banner').getByText(nomeEmpresa, { exact: true }),
        ).toBeVisible();
        await expect(page.getByRole('navigation', { name: 'Principal' })).toHaveCount(0);
        await expect(page.getByText(contas.a.email)).toHaveCount(0);
        await verificarAxe(page, 'empresa indisponível');

        // Logout não exige instalação ativa (operations §4).
        await page.getByRole('banner').getByRole('button', { name: 'Sair' }).click();
        await esperarEntrada(page);
    } finally {
        reiniciarAtiva();
    }
});

test('indisponibilidade: referência e "Tentar novamente" recupera após a falha', async ({
    page,
}) => {
    await page.route('**/api/v1/tenant', (rota) =>
        rota.fulfill(problema(503, 'DEPENDENCY_UNAVAILABLE')),
    );
    await page.goto('/');

    await expect(
        page.getByRole('heading', { name: 'Serviço indisponível', level: 1 }),
    ).toBeVisible();
    await expect(page.getByText(TRACE_ID)).toBeVisible();
    await expect(page.getByRole('button', { name: 'Copiar referência' })).toBeVisible();
    await verificarAxe(page, 'indisponibilidade');

    await page.unroute('**/api/v1/tenant');
    await page.getByRole('button', { name: 'Tentar novamente' }).click();
    await esperarEntrada(page);
    await expect(page.getByText(ambiente().nomeEmpresa, { exact: true })).toBeVisible();
});

test('nova versão: buildId diferente mostra o aviso não modal com "Recarregar"', async ({
    page,
}) => {
    await page.route('**/api/v1/tenant', async (rota) => {
        const resposta = await rota.fetch();
        const corpo = (await resposta.json()) as Record<string, unknown>;
        await rota.fulfill({ response: resposta, json: { ...corpo, buildId: '0'.repeat(32) } });
    });
    await page.goto('/entrar');

    const aviso = page.getByRole('status').filter({ hasText: 'Nova versão disponível' });
    await expect(aviso).toBeVisible();
    await expect(aviso.getByRole('button', { name: 'Recarregar' })).toBeVisible();
    // Não modal: a entrada continua utilizável.
    await expect(page.getByLabel('Email')).toBeEditable();
    await verificarAxe(page, 'nova versão');
});

test('recarga única por chunk ausente: recarrega uma vez; na recarga mostra "Recarregar"', async ({
    page,
    rede,
}) => {
    // A L3 não tem chunks sob demanda: o evento do Vite é disparado no navegador real.
    const dispararPreloadError = () =>
        page.evaluate(() => {
            window.dispatchEvent(new Event('vite:preloadError', { cancelable: true }));
        });

    await page.goto('/entrar');
    await esperarEntrada(page);
    const marca = rede.marcar();

    const recarga = page.waitForEvent('load');
    await dispararPreloadError();
    await recarga;
    expect(rede.desde(marca).filter((requisicao) => requisicao.documento)).toHaveLength(1);
    await esperarEntrada(page);

    // A navegação atual já é recarga: não recarrega de novo, mostra indisponibilidade.
    await dispararPreloadError();
    await expect(
        page.getByRole('heading', { name: 'Serviço indisponível', level: 1 }),
    ).toBeVisible();
    await expect(page.getByRole('button', { name: 'Recarregar' })).toBeVisible();
    expect(rede.desde(marca).filter((requisicao) => requisicao.documento)).toHaveLength(1);
    await verificarAxe(page, 'indisponibilidade com Recarregar');
});

test('deep link /contexto sem sessão → /entrar → após login /contexto', async ({ page }) => {
    await page.goto('/contexto');
    await esperarEntrada(page);
    expect(new URL(page.url()).search).toBe('');

    await entrar(page, ambiente().contas.a);
    await expect(page).toHaveURL(/\/contexto$/);
    await expect(page.getByRole('main').getByRole('heading', { name: 'Meu acesso' })).toBeVisible();
});

test('página não encontrada sem sessão (simples) e com sessão (dentro da casca)', async ({
    page,
}) => {
    await page.goto('/inexistente');
    await expect(page.getByRole('heading', { name: 'Página não encontrada' })).toBeVisible();
    await expect(page.getByRole('link', { name: 'Ir para a entrada' })).toBeVisible();
    await expect(page.getByRole('banner')).toHaveCount(0);
    await verificarAxe(page, 'não encontrada sem sessão');

    await entrarAteContexto(page, ambiente().contas.a);
    await page.goto('/inexistente');
    await expect(
        page.getByRole('main').getByRole('heading', { name: 'Página não encontrada' }),
    ).toBeVisible();
    await expect(page.getByRole('link', { name: 'Ir para Meu acesso' })).toBeVisible();
    await expect(page.getByRole('banner')).toBeVisible();
    await verificarAxe(page, 'não encontrada com sessão');
});

test('página servida com CSP e no-store', async ({ page }) => {
    for (const caminho of ['/', '/entrar', '/contexto']) {
        const resposta = await page.request.get(caminho);
        expect(resposta.status(), caminho).toBe(200);
        const cabecalhos = resposta.headers();
        expect(cabecalhos['content-security-policy'], caminho).toContain("default-src 'self'");
        expect(cabecalhos['content-security-policy'], caminho).not.toContain('unsafe-inline');
        expect(cabecalhos['cache-control'], caminho).toContain('no-store');
    }
});
