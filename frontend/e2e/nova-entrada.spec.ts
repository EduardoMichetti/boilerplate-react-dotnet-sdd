import type { Locator, Page } from '@playwright/test';
import {
    ambiente,
    entrar,
    entrarAteContexto,
    expect,
    ganharFoco,
    revogarSessoes,
    test,
    verificarAxe,
    type ContaSintetica,
    type RegistroRede,
} from './support/fixtures';

/**
 * Nova entrada no próprio local e várias abas (T213; ui.md §4, §6 e §9). A expiração é provocada
 * por revogação (`-RevogarSessoes`), permitida por ui.md §9; a expiração real por inatividade é
 * provada no backend (T149).
 */

const ME = '/api/v1/me';
const SESSOES = '/api/v1/sessions';

function dialogo(pagina: Page): Locator {
    return pagina.getByRole('dialog', { name: 'Entre novamente' });
}

/** Revoga a sessão e leva a aba ao diálogo pela revalidação de foco. */
async function expirarEAbrirDialogo(pagina: Page, conta: ContaSintetica): Promise<void> {
    revogarSessoes(conta);
    await ganharFoco(pagina);
    await expect(dialogo(pagina)).toBeVisible();
}

/** Nada da casca (cabeçalho, navegação, conteúdo) visível ou na árvore de acessibilidade. */
async function esperarCascaEscondida(pagina: Page, conta: ContaSintetica): Promise<void> {
    const area = pagina.locator('[data-area-protegida]');
    await expect(area).toHaveAttribute('hidden', '');
    await expect(area).toHaveAttribute('inert', '');
    await expect(pagina.getByRole('banner')).toHaveCount(0);
    await expect(pagina.getByRole('navigation')).toHaveCount(0);
    await expect(pagina.getByRole('main')).toHaveCount(0);
    // Texto renderizado (innerText ignora o que está `hidden`): nem nome nem email da conta.
    const corpo = pagina.locator('body');
    await expect(corpo).not.toContainText(conta.nome, { useInnerText: true });
    await expect(corpo).not.toContainText(conta.email, { useInnerText: true });
    await expect(pagina.getByRole('heading', { name: 'Meu acesso' })).toHaveCount(0);
}

/**
 * Tab e Shift+Tab nunca levam o foco à página atrás do diálogo. Com o `<dialog>` nativo (D35), o
 * Chromium deixa o foco passar do último/primeiro elemento à interface do navegador
 * (`activeElement` = `body`) e o próximo Tab volta ao diálogo — comportamento da plataforma
 * aceito pelo mantenedor (checkpoint Q5). A casca, `hidden` + `inert`, nunca recebe foco.
 */
async function esperarFocoPreso(pagina: Page): Promise<void> {
    const sequencia = [...Array<string>(6).fill('Tab'), ...Array<string>(6).fill('Shift+Tab')];
    let anterior: string | undefined;
    for (const tecla of sequencia) {
        await pagina.keyboard.press(tecla);
        const local = await pagina.evaluate(() => {
            const ativo = document.activeElement;
            if (ativo === null || ativo === document.body) {
                return 'navegador';
            }
            return ativo.closest('dialog') !== null ? 'dialogo' : 'pagina';
        });
        expect(local, `foco após ${tecla} nunca na página atrás do diálogo`).not.toBe('pagina');
        if (anterior === 'navegador') {
            expect(local, `após sair ao navegador, ${tecla} volta ao diálogo`).toBe('dialogo');
        }
        anterior = local;
    }
}

function metodosNaoSeguros(rede: RegistroRede, marca: number, pagina: Page): string[] {
    return rede.chamadasApi(marca, pagina).filter((chamada) => !chamada.startsWith('GET '));
}

test('expiração: casca inteira escondida e inerte; mesma conta restaura casca, tela e foco', async ({
    page,
    rede,
}) => {
    const { nomeEmpresa, contas } = ambiente();
    await page.setViewportSize({ width: 900, height: 800 });
    await entrarAteContexto(page, contas.a);

    // Estado da casca a preservar: trilho expandido e foco no botão.
    await page.getByRole('button', { name: 'Expandir menu' }).click();
    const recolher = page.getByRole('button', { name: 'Recolher menu' });
    await expect(recolher).toHaveAttribute('aria-expanded', 'true');
    await recolher.focus();

    await expirarEAbrirDialogo(page, contas.a);
    await esperarCascaEscondida(page, contas.a);

    const caixa = dialogo(page);
    await expect(caixa.getByText(nomeEmpresa, { exact: true })).toBeVisible();
    await expect(
        caixa.getByText('Sua sessão foi encerrada. Entre novamente para continuar.'),
    ).toBeVisible();
    await expect(caixa.getByLabel('Email')).toBeFocused();
    await expect(caixa.getByLabel('Email')).toHaveValue('');
    await expect(caixa.getByLabel('Senha')).toHaveValue('');

    // Acessibilidade do diálogo: axe, foco preso, Esc não fecha.
    await verificarAxe(page, 'diálogo de nova entrada');
    await esperarFocoPreso(page);
    await page.keyboard.press('Escape');
    await expect(caixa).toBeVisible();

    const marca = rede.marcar();
    await entrar(caixa, contas.a);
    await expect(caixa).toBeHidden();

    // Casca e tela intactas, trilho ainda expandido, foco devolvido.
    await expect(page.locator('[data-area-protegida]')).not.toHaveAttribute('hidden', '');
    await expect(page.getByRole('banner').getByText(contas.a.nome, { exact: true })).toBeVisible();
    await expect(
        page.getByRole('main').getByText(`${contas.a.nome} (${contas.a.email})`),
    ).toBeVisible();
    await expect(recolher).toHaveAttribute('aria-expanded', 'true');
    await expect(recolher).toBeFocused();

    // Após a restauração só leituras foram repetidas: o único método não seguro é o próprio login.
    await expect.poll(() => rede.chamadasApi(marca, page)).toContain(`GET /api/v1/context`);
    expect(metodosNaoSeguros(rede, marca, page)).toEqual([`POST ${SESSOES}`]);
});

test('expiração a 375 px: o painel "Menu" aberto continua aberto após a restauração', async ({
    page,
}) => {
    const { contas } = ambiente();
    await page.setViewportSize({ width: 375, height: 800 });
    await entrarAteContexto(page, contas.a);

    const menu = page.getByRole('banner').getByRole('button', { name: 'Menu' });
    await menu.click();
    await expect(menu).toHaveAttribute('aria-expanded', 'true');

    await expirarEAbrirDialogo(page, contas.a);
    await esperarCascaEscondida(page, contas.a);
    await verificarAxe(page, 'diálogo de nova entrada a 375 px');

    await entrar(dialogo(page), contas.a);
    await expect(dialogo(page)).toBeHidden();
    await expect(menu).toHaveAttribute('aria-expanded', 'true');
    await expect(page.getByRole('navigation', { name: 'Principal' })).toBeVisible();
});

test('troca de conta no diálogo: nada da conta anterior no DOM', async ({ page }) => {
    const { contas } = ambiente();
    await entrarAteContexto(page, contas.a);

    await expirarEAbrirDialogo(page, contas.a);
    await entrar(dialogo(page), contas.b);

    await expect(dialogo(page)).toBeHidden();
    await expect(page).toHaveURL(/\/contexto$/);
    await expect(
        page.getByRole('main').getByText(`${contas.b.nome} (${contas.b.email})`),
    ).toBeVisible();
    await expect(page.getByRole('banner').getByText(contas.b.nome, { exact: true })).toBeVisible();
    const html = await page.content();
    expect(html).not.toContain(contas.a.email);
    expect(html).not.toContain(contas.a.nome);
});

test('sair com sessão já revogada: entrada com aviso, sem diálogo; a outra aba recebe o logout', async ({
    page,
    context,
}) => {
    const { contas } = ambiente();
    await entrarAteContexto(page, contas.a);
    const outra = await context.newPage();
    await outra.goto('/contexto');
    await expect(
        outra.getByRole('main').getByRole('heading', { name: 'Meu acesso' }),
    ).toBeVisible();

    revogarSessoes(contas.a);
    const saida = page.waitForResponse(
        (resposta) =>
            resposta.request().method() === 'DELETE' &&
            new URL(resposta.url()).pathname === `${SESSOES}/current`,
    );
    await page.getByRole('banner').getByRole('button', { name: 'Sair' }).click();
    expect((await saida).status()).toBe(401);

    await expect(page).toHaveURL(/\/entrar$/);
    await expect(page.getByText('Sua sessão foi encerrada.', { exact: true })).toBeVisible();
    await expect(dialogo(page)).toHaveCount(0);

    await expect(outra).toHaveURL(/\/entrar$/);
    await expect(outra.getByText('Você saiu em outra aba.')).toBeVisible();
    await expect(dialogo(outra)).toHaveCount(0);
});

test('várias abas: logout 204 em A leva B à entrada com aviso', async ({ page, context }) => {
    const { contas } = ambiente();
    await entrarAteContexto(page, contas.a);
    const abaB = await context.newPage();
    await abaB.goto('/contexto');
    await expect(abaB.getByRole('main').getByRole('heading', { name: 'Meu acesso' })).toBeVisible();

    await page.getByRole('banner').getByRole('button', { name: 'Sair' }).click();
    await expect(page).toHaveURL(/\/entrar$/);

    await expect(abaB).toHaveURL(/\/entrar$/);
    await expect(abaB.getByText('Você saiu em outra aba.')).toBeVisible();
    await verificarAxe(abaB, 'saída por outra aba');
});

test('várias abas: revogação → A no diálogo, B mantém até o foco; nova entrada em A restaura B sem diálogo', async ({
    page,
    context,
    rede,
}) => {
    const { contas } = ambiente();
    await entrarAteContexto(page, contas.a);
    const abaB = await context.newPage();
    await abaB.goto('/contexto');
    const conteudoB = abaB.getByRole('main').getByText(`${contas.a.nome} (${contas.a.email})`);
    await expect(conteudoB).toBeVisible();

    await expirarEAbrirDialogo(page, contas.a);
    // Revogação não gera mensagem entre abas: B continua com o conteúdo até a próxima chamada.
    await expect(conteudoB).toBeVisible();
    await expect(dialogo(abaB)).toHaveCount(0);

    await entrar(dialogo(page), contas.a);
    await expect(dialogo(page)).toBeHidden();

    const marca = rede.marcar();
    await ganharFoco(abaB);
    await expect.poll(() => rede.chamadasApi(marca, abaB)).toContain(`GET ${ME}`);
    await expect(conteudoB).toBeVisible();
    await expect(dialogo(abaB)).toHaveCount(0);
});

test('várias abas: outra conta em A → B descarta o estado ao ganhar foco', async ({
    page,
    context,
}) => {
    const { contas } = ambiente();
    await entrarAteContexto(page, contas.a);
    const abaB = await context.newPage();
    await abaB.goto('/contexto');
    await expect(
        abaB.getByRole('main').getByText(`${contas.a.nome} (${contas.a.email})`),
    ).toBeVisible();

    await expirarEAbrirDialogo(page, contas.a);
    await entrar(dialogo(page), contas.b);
    await expect(
        page.getByRole('main').getByText(`${contas.b.nome} (${contas.b.email})`),
    ).toBeVisible();

    await ganharFoco(abaB);
    await expect(
        abaB.getByRole('main').getByText(`${contas.b.nome} (${contas.b.email})`),
    ).toBeVisible();
    await expect(abaB).toHaveURL(/\/contexto$/);
    expect(await abaB.content()).not.toContain(contas.a.email);
});

test('novas entradas simultâneas da mesma conta: a que recebe 409 revalida /me uma vez e restaura sem diálogo', async ({
    page,
    context,
    rede,
}) => {
    // Com a sessão anterior revogada os dois logins chegam anônimos e ambos recebem 201: o 409
    // real exige duas trocas concorrentes de uma sessão ainda válida e é provado no backend
    // (TestesConcorrenciaSessaoLockout). Aqui a aba B recebe 409 SESSION_CONFLICT simulado
    // enquanto a aba A conclui a nova entrada real (decisão do mantenedor, checkpoint Q5).
    const { contas } = ambiente();
    await entrarAteContexto(page, contas.a);
    const abaB = await context.newPage();
    await abaB.goto('/contexto');
    await expect(abaB.getByRole('main').getByRole('heading', { name: 'Meu acesso' })).toBeVisible();

    revogarSessoes(contas.a);
    await ganharFoco(page);
    await ganharFoco(abaB);
    await expect(dialogo(page)).toBeVisible();
    await expect(dialogo(abaB)).toBeVisible();

    const marca = rede.marcar();
    await entrar(dialogo(page), contas.a);
    await expect(dialogo(page)).toBeHidden();

    await abaB.route(`**${SESSOES}`, (rota) =>
        rota.request().method() === 'POST'
            ? rota.fulfill({
                  status: 409,
                  contentType: 'application/problem+json',
                  body: JSON.stringify({
                      title: 'Conflito de sessão',
                      status: 409,
                      code: 'SESSION_CONFLICT',
                      traceId: '00-4bf92f3577b34da6a3ce929d0e0e4736-00f067aa0ba902b7-01',
                  }),
              })
            : rota.continue(),
    );
    await entrar(dialogo(abaB), contas.a);

    for (const aba of [page, abaB]) {
        await expect(dialogo(aba)).toBeHidden();
        await expect(
            aba.getByRole('main').getByText(`${contas.a.nome} (${contas.a.email})`),
        ).toBeVisible();
        expect(
            rede.chamadasApi(marca, aba).filter((chamada) => chamada === `POST ${SESSOES}`),
        ).toHaveLength(1);
    }

    // A aba que recebeu 409 faz exatamente um GET /me depois do login, sem novo POST (D38).
    const chamadasB = rede.chamadasApi(marca, abaB);
    const aposLogin = chamadasB.slice(chamadasB.indexOf(`POST ${SESSOES}`) + 1);
    expect(aposLogin.filter((chamada) => chamada === `GET ${ME}`)).toHaveLength(1);
    expect(aposLogin.filter((chamada) => !chamada.startsWith('GET '))).toEqual([]);
});
