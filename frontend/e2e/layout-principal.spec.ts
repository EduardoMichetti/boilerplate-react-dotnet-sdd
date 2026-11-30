import type { Locator, Page } from '@playwright/test';
import {
    ambiente,
    entrarAteContexto,
    expect,
    reiniciarAtiva,
    reiniciarInativa,
    test,
    verificarAxe,
} from './support/fixtures';

/**
 * Casca autenticada (T225; ADR 0007 §3, D39, G38, G39; ui.md §2.1, §7 e §9), contra a API
 * servindo a interface. Navegação nas três faixas, tudo por teclado.
 */

async function largura(elemento: Locator): Promise<number> {
    const caixa = await elemento.boundingBox();
    if (caixa === null) {
        throw new Error('Elemento sem caixa (não renderizado).');
    }
    return caixa.width;
}

async function esperarAlvoToque(elemento: Locator, nome: string): Promise<void> {
    const caixa = await elemento.boundingBox();
    expect(caixa, nome).not.toBeNull();
    expect(caixa?.width ?? 0, `${nome}: largura ≥ 44 px`).toBeGreaterThanOrEqual(44);
    expect(caixa?.height ?? 0, `${nome}: altura ≥ 44 px`).toBeGreaterThanOrEqual(44);
}

function navegacao(pagina: Page): Locator {
    return pagina.getByRole('navigation', { name: 'Principal' });
}

test('landmarks, "Pular para o conteúdo", item ativo, cabeçalho e Sair', async ({ page }) => {
    const { nomeEmpresa, contas } = ambiente();
    await entrarAteContexto(page, contas.a);

    await expect(page.getByRole('banner')).toHaveCount(1);
    await expect(navegacao(page)).toHaveCount(1);
    await expect(page.getByRole('main')).toHaveCount(1);
    await expect(page.getByRole('banner').getByText(nomeEmpresa, { exact: true })).toBeVisible();
    await expect(page.getByRole('banner').getByText(contas.a.nome, { exact: true })).toBeVisible();
    await expect(navegacao(page).getByRole('link', { name: 'Meu acesso' })).toHaveAttribute(
        'aria-current',
        'page',
    );

    // Carga nova da página: o primeiro Tab foca "Pular para o conteúdo"; Enter leva ao <main>.
    await page.reload();
    await expect(page.getByRole('main').getByRole('heading', { name: 'Meu acesso' })).toBeVisible();
    await page.keyboard.press('Tab');
    const pular = page.getByRole('link', { name: 'Pular para o conteúdo' });
    await expect(pular).toBeFocused();
    await expect(pular).toBeVisible();
    await page.keyboard.press('Enter');
    await expect(page.getByRole('main')).toBeFocused();
    await verificarAxe(page, 'casca a 1280 px');

    const sair = page.getByRole('banner').getByRole('button', { name: 'Sair' });
    await sair.focus();
    const saida = page.waitForResponse(
        (resposta) =>
            resposta.request().method() === 'DELETE' &&
            new URL(resposta.url()).pathname === '/api/v1/sessions/current',
    );
    await page.keyboard.press('Enter');
    expect((await saida).status()).toBe(204);
    await expect(page).toHaveURL(/\/entrar$/);
});

test('três faixas de navegação (G38) por teclado, com axe em cada uma', async ({ page }) => {
    const { contas } = ambiente();
    await entrarAteContexto(page, contas.a);
    const link = navegacao(page).getByRole('link', { name: 'Meu acesso' });

    // ≥ lg (1280 px): coluna lateral expandida com rótulo; sem botões de menu.
    await expect(navegacao(page)).toBeVisible();
    expect(await largura(navegacao(page))).toBeGreaterThanOrEqual(200);
    expect(await largura(link.getByText('Meu acesso'))).toBeGreaterThan(20);
    await expect(page.getByRole('button', { name: /menu/i })).toHaveCount(0);

    // md–lg (900 px): trilho com ícones e "Expandir menu" alternando aria-expanded.
    await page.setViewportSize({ width: 900, height: 800 });
    const expandir = page.getByRole('button', { name: 'Expandir menu' });
    await expect(expandir).toHaveAttribute('aria-expanded', 'false');
    await expect(expandir).toHaveAttribute('aria-controls', 'navegacao-principal');
    expect(await largura(navegacao(page))).toBeLessThan(100);
    await expect(link).toBeVisible();
    await verificarAxe(page, 'trilho recolhido a 900 px');

    await expandir.focus();
    await page.keyboard.press('Enter');
    const recolher = page.getByRole('button', { name: 'Recolher menu' });
    await expect(recolher).toHaveAttribute('aria-expanded', 'true');
    expect(await largura(navegacao(page))).toBeGreaterThanOrEqual(200);
    await verificarAxe(page, 'trilho expandido a 900 px');
    await page.keyboard.press('Enter');
    await expect(page.getByRole('button', { name: 'Expandir menu' })).toHaveAttribute(
        'aria-expanded',
        'false',
    );

    // < md (375 px): botão "Menu" no cabeçalho abre o painel abaixo da barra.
    await page.setViewportSize({ width: 375, height: 800 });
    const cabecalho = page.getByRole('banner');
    const menu = cabecalho.getByRole('button', { name: 'Menu' });
    await expect(menu).toHaveAttribute('aria-expanded', 'false');
    await expect(menu).toHaveAttribute('aria-controls', 'navegacao-principal');
    await expect(navegacao(page)).toHaveCount(0);
    await expect(cabecalho.getByText(contas.a.nome, { exact: true })).toHaveCount(0);
    await verificarAxe(page, 'painel fechado a 375 px');

    const tituloAntes = await page
        .getByRole('main')
        .getByRole('heading', { level: 1 })
        .boundingBox();
    await menu.focus();
    await page.keyboard.press('Enter');
    await expect(menu).toHaveAttribute('aria-expanded', 'true');
    await expect(navegacao(page)).toBeVisible();
    await expect(navegacao(page).getByText(contas.a.nome, { exact: true })).toBeVisible();

    // Abaixo da barra e empurrando o conteúdo (sem sobreposição).
    const caixaCabecalho = await cabecalho.boundingBox();
    const caixaPainel = await navegacao(page).boundingBox();
    const tituloDepois = await page
        .getByRole('main')
        .getByRole('heading', { level: 1 })
        .boundingBox();
    expect(caixaPainel?.y ?? 0).toBeGreaterThanOrEqual(
        (caixaCabecalho?.y ?? 0) + (caixaCabecalho?.height ?? 0) - 1,
    );
    expect(tituloDepois?.y ?? 0).toBeGreaterThan(tituloAntes?.y ?? 0);
    expect(tituloDepois?.y ?? 0).toBeGreaterThanOrEqual(
        (caixaPainel?.y ?? 0) + (caixaPainel?.height ?? 0) - 1,
    );

    // Alvos de toque ≥ 44 × 44 px a 375 px (G39).
    await esperarAlvoToque(menu, 'botão Menu');
    await esperarAlvoToque(cabecalho.getByRole('button', { name: 'Sair' }), 'botão Sair');
    await esperarAlvoToque(
        navegacao(page).getByRole('link', { name: 'Meu acesso' }),
        'item Meu acesso',
    );
    await verificarAxe(page, 'painel aberto a 375 px');

    // Esc fecha e devolve o foco ao botão.
    await page.keyboard.press('Escape');
    await expect(menu).toHaveAttribute('aria-expanded', 'false');
    await expect(menu).toBeFocused();
    await expect(navegacao(page)).toHaveCount(0);

    // Escolher "Meu acesso" fecha o painel.
    await page.keyboard.press('Enter');
    await expect(menu).toHaveAttribute('aria-expanded', 'true');
    await navegacao(page).getByRole('link', { name: 'Meu acesso' }).focus();
    await page.keyboard.press('Enter');
    await expect(menu).toHaveAttribute('aria-expanded', 'false');
    await expect(page).toHaveURL(/\/contexto$/);
});

test('empresa indisponível: cabeçalho com Sair e sem navegação', async ({ page }) => {
    const { nomeEmpresa, contas } = ambiente();
    await entrarAteContexto(page, contas.a);

    reiniciarInativa();
    try {
        await page.reload();
        await expect(
            page.getByRole('main').getByText('Empresa indisponível no momento.'),
        ).toBeVisible();
        await expect(
            page.getByRole('banner').getByText(nomeEmpresa, { exact: true }),
        ).toBeVisible();
        await expect(page.getByRole('banner').getByRole('button', { name: 'Sair' })).toBeVisible();
        await expect(navegacao(page)).toHaveCount(0);
        await page.setViewportSize({ width: 375, height: 800 });
        await expect(page.getByRole('button', { name: 'Menu' })).toHaveCount(0);
        await verificarAxe(page, 'empresa indisponível a 375 px');
    } finally {
        reiniciarAtiva();
    }
});

test('não encontrada dentro da casca com sessão e fora sem sessão; troca de rota sem recarregar', async ({
    page,
    rede,
}) => {
    await page.goto('/inexistente');
    await expect(page.getByRole('heading', { name: 'Página não encontrada' })).toBeVisible();
    await expect(page.getByRole('link', { name: 'Ir para a entrada' })).toHaveAttribute(
        'href',
        '/entrar',
    );
    await expect(page.getByRole('banner')).toHaveCount(0);
    await expect(navegacao(page)).toHaveCount(0);

    await entrarAteContexto(page, ambiente().contas.a);
    await page.goto('/inexistente');
    const conteudo = page.getByRole('main');
    await expect(conteudo.getByRole('heading', { name: 'Página não encontrada' })).toBeVisible();
    await expect(page.getByRole('banner')).toBeVisible();
    await expect(navegacao(page)).toBeVisible();
    await verificarAxe(page, 'não encontrada na casca');

    // Troca de rota dentro da casca: sem nova navegação de documento; foco no título.
    const marca = rede.marcar();
    const irPara = conteudo.getByRole('link', { name: 'Ir para Meu acesso' });
    await expect(irPara).toHaveAttribute('href', '/contexto');
    await irPara.focus();
    await page.keyboard.press('Enter');
    await expect(page).toHaveURL(/\/contexto$/);
    await expect(conteudo.getByRole('heading', { name: 'Meu acesso', level: 1 })).toBeFocused();
    expect(rede.desde(marca, page).filter((requisicao) => requisicao.documento)).toEqual([]);
});
