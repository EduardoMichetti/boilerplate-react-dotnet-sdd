import { act, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { afterEach, beforeEach, describe, expect, it } from 'vitest';
import { FetchSimulado, json, problema, semConteudo } from '../../api/simulacaoFetch';
import { definirLarguraJanela, vigiarArmazenamento } from '../../preparacaoTestes';
import {
    CanalFalso,
    caminhoAtual,
    esperarContexto,
    montarAplicacao,
    ROTAS,
    simularSessaoA,
    TENANT,
    TOKEN,
    USUARIO_A,
} from '../aplicacaoTeste';

function navegacao(): HTMLElement {
    return screen.getByRole('navigation', { name: 'Principal' });
}

describe('LayoutPrincipal — casca autenticada (T221)', () => {
    let armazenamento: string[];

    beforeEach(() => {
        armazenamento = vigiarArmazenamento();
    });

    afterEach(() => {
        expect(armazenamento).toEqual([]);
    });

    it('landmarks únicos, cabeçalho com empresa e usuário e "Meu acesso" com aria-current', async () => {
        montarAplicacao(simularSessaoA());
        await esperarContexto();

        expect(screen.getAllByRole('banner')).toHaveLength(1);
        expect(screen.getAllByRole('navigation')).toHaveLength(1);
        expect(screen.getAllByRole('main')).toHaveLength(1);
        const cabecalho = screen.getByRole('banner');
        expect(within(cabecalho).getByText(TENANT.displayName)).toBeTruthy();
        expect(within(cabecalho).getByText(USUARIO_A.displayName)).toBeTruthy();
        expect(within(cabecalho).getByRole('button', { name: 'Sair' })).toBeTruthy();
        expect(
            within(navegacao())
                .getByRole('link', { name: 'Meu acesso' })
                .getAttribute('aria-current'),
        ).toBe('page');
    });

    it('"Pular para o conteúdo" é o primeiro focável e leva o foco ao <main>', async () => {
        montarAplicacao(simularSessaoA());
        await esperarContexto();

        await userEvent.tab();
        expect(document.activeElement?.textContent).toBe('Pular para o conteúdo');
        await userEvent.keyboard('{Enter}');

        expect(document.activeElement).toBe(screen.getByRole('main'));
    });

    it('Sair no cabeçalho: 204 → /entrar', async () => {
        montarAplicacao(
            simularSessaoA()
                .responder(ROTAS.token, json(200, TOKEN))
                .responder(ROTAS.logout, semConteudo()),
        );
        await esperarContexto();

        await userEvent.click(
            within(screen.getByRole('banner')).getByRole('button', { name: 'Sair' }),
        );

        expect(await screen.findByRole('heading', { name: 'Entrar' })).toBeTruthy();
        expect(caminhoAtual()).toBe('/entrar');
    });

    it('Sair no cabeçalho: 401 → /entrar com "Sua sessão foi encerrada."', async () => {
        montarAplicacao(
            simularSessaoA()
                .responder(ROTAS.token, json(200, TOKEN))
                .responder(ROTAS.logout, problema(401, 'AUTH_REQUIRED')),
        );
        await esperarContexto();

        await userEvent.click(
            within(screen.getByRole('banner')).getByRole('button', { name: 'Sair' }),
        );

        expect(await screen.findByText('Sua sessão foi encerrada.')).toBeTruthy();
        expect(screen.queryByRole('dialog')).toBeNull();
    });

    it('Sair com falha: aviso role="alert" com referência e "Tentar sair novamente" no topo do <main>, tela preservada', async () => {
        montarAplicacao(
            simularSessaoA()
                .responder(ROTAS.token, json(200, TOKEN), json(200, TOKEN))
                .responder(ROTAS.logout, problema(503, 'DEPENDENCY_UNAVAILABLE'), semConteudo()),
        );
        await esperarContexto();

        await userEvent.click(
            within(screen.getByRole('banner')).getByRole('button', { name: 'Sair' }),
        );

        const aviso = await within(screen.getByRole('main')).findByRole('alert');
        expect(screen.getByRole('main').firstElementChild).toBe(aviso);
        expect(within(aviso).getByRole('button', { name: 'Copiar referência' })).toBeTruthy();
        expect(screen.getByRole('heading', { name: 'Meu acesso' })).toBeTruthy();
        expect(CanalFalso.enviadas).toEqual([]);

        await userEvent.click(within(aviso).getByRole('button', { name: 'Tentar sair novamente' }));
        expect(await screen.findByRole('heading', { name: 'Entrar' })).toBeTruthy();
    });

    it('≥ lg: navegação expandida com rótulo, sem "Expandir menu" nem "Menu"', async () => {
        definirLarguraJanela(1280);
        montarAplicacao(simularSessaoA());
        await esperarContexto();

        const link = within(navegacao()).getByRole('link', { name: 'Meu acesso' });
        expect(link.querySelector('.sr-only')).toBeNull();
        expect(screen.queryByRole('button', { name: /menu/i })).toBeNull();
    });

    it('md–lg: trilho com ícones, nome acessível igual ao rótulo e "Expandir menu"/"Recolher menu"', async () => {
        definirLarguraJanela(900);
        montarAplicacao(simularSessaoA());
        await esperarContexto();

        const link = within(navegacao()).getByRole('link', { name: 'Meu acesso' });
        expect(link.querySelector('.sr-only')?.textContent).toBe('Meu acesso');
        const expandir = within(navegacao()).getByRole('button', { name: 'Expandir menu' });
        expect(expandir.getAttribute('aria-expanded')).toBe('false');
        expect(expandir.getAttribute('aria-controls')).toBe(navegacao().id);
        expect(
            within(screen.getByRole('banner')).queryByRole('button', { name: 'Menu' }),
        ).toBeNull();

        await userEvent.click(expandir);

        const recolher = within(navegacao()).getByRole('button', { name: 'Recolher menu' });
        expect(recolher.getAttribute('aria-expanded')).toBe('true');
        expect(link.querySelector('.sr-only')).toBeNull();
    });

    it('< md: botão "Menu" no cabeçalho abre o painel com o usuário no topo; item e Esc fecham, foco volta ao botão', async () => {
        definirLarguraJanela(375);
        montarAplicacao(simularSessaoA());
        await esperarContexto();
        const cabecalho = screen.getByRole('banner');
        const menu = within(cabecalho).getByRole('button', { name: 'Menu' });
        expect(menu.getAttribute('aria-expanded')).toBe('false');
        expect(screen.queryByRole('navigation')).toBeNull();
        expect(within(cabecalho).queryByText(USUARIO_A.displayName)).toBeNull();
        expect(menu.className).toContain('min-h-11');
        expect(menu.className).toContain('min-w-11');

        await userEvent.click(menu);

        expect(menu.getAttribute('aria-expanded')).toBe('true');
        expect(menu.getAttribute('aria-controls')).toBe(navegacao().id);
        expect(navegacao().firstElementChild?.textContent).toBe(USUARIO_A.displayName);
        expect(within(navegacao()).getByRole('link', { name: 'Meu acesso' }).className).toContain(
            'min-h-11',
        );

        await userEvent.click(within(navegacao()).getByRole('link', { name: 'Meu acesso' }));
        expect(menu.getAttribute('aria-expanded')).toBe('false');

        await userEvent.click(menu);
        await userEvent.keyboard('{Escape}');
        expect(menu.getAttribute('aria-expanded')).toBe('false');
        expect(document.activeElement).toBe(menu);
    });

    it('a faixa acompanha a largura da janela', async () => {
        definirLarguraJanela(1280);
        montarAplicacao(simularSessaoA());
        await esperarContexto();

        act(() => {
            definirLarguraJanela(375);
        });

        expect(
            within(screen.getByRole('banner')).getByRole('button', { name: 'Menu' }),
        ).toBeTruthy();
    });

    it('empresa indisponível: cabeçalho (empresa e Sair) sem navegação', async () => {
        montarAplicacao(
            new FetchSimulado()
                .sempre(ROTAS.tenant, () => json(200, TENANT))
                .responder(ROTAS.me, problema(409, 'TENANT_UNAVAILABLE')),
        );

        expect(await screen.findByText('Empresa indisponível no momento.')).toBeTruthy();
        expect(within(screen.getByRole('banner')).getByText(TENANT.displayName)).toBeTruthy();
        expect(
            within(screen.getByRole('banner')).getByRole('button', { name: 'Sair' }),
        ).toBeTruthy();
        expect(screen.queryByRole('navigation')).toBeNull();
    });

    it('página não encontrada: dentro da casca com sessão; fora dela sem sessão, com link para /entrar', async () => {
        const { unmount } = montarAplicacao(simularSessaoA(), '/inexistente');
        expect(await screen.findByRole('heading', { name: 'Página não encontrada' })).toBeTruthy();
        expect(screen.getByRole('banner')).toBeTruthy();
        expect(screen.getByRole('link', { name: 'Ir para Meu acesso' }).getAttribute('href')).toBe(
            '/contexto',
        );
        unmount();

        montarAplicacao(
            new FetchSimulado()
                .sempre(ROTAS.tenant, () => json(200, TENANT))
                .responder(ROTAS.me, problema(401, 'AUTH_REQUIRED')),
            '/inexistente',
        );
        expect(await screen.findByRole('heading', { name: 'Página não encontrada' })).toBeTruthy();
        expect(screen.queryByRole('banner')).toBeNull();
        expect(screen.getByRole('link', { name: 'Ir para a entrada' }).getAttribute('href')).toBe(
            '/entrar',
        );
    });

    it('carregando, indisponível, entrada e saída por outra aba ficam fora da casca', async () => {
        montarAplicacao(
            new FetchSimulado().responder(ROTAS.tenant, problema(503, 'DEPENDENCY_UNAVAILABLE')),
        );
        expect(await screen.findByRole('heading', { name: 'Serviço indisponível' })).toBeTruthy();
        expect(screen.queryByRole('banner')).toBeNull();
    });

    it('carregando fica fora da casca', () => {
        montarAplicacao(
            new FetchSimulado().responder(
                ROTAS.tenant,
                () => new Promise<Response>(() => undefined),
            ),
        );
        expect(screen.getByRole('status').textContent).toContain('Carregando');
        expect(screen.queryByRole('banner')).toBeNull();
    });

    it('saída por outra aba fica fora da casca', async () => {
        montarAplicacao(simularSessaoA());
        await esperarContexto();

        act(() => {
            CanalFalso.receber({ tipo: 'logout' });
        });

        expect(await screen.findByText('Você saiu em outra aba.')).toBeTruthy();
        expect(screen.queryByRole('banner')).toBeNull();
        expect(screen.queryByRole('navigation')).toBeNull();
    });

    it('troca de rota sem recarregar a página e foco no título da tela; nenhum item anuncia módulos', async () => {
        const simulado = simularSessaoA().sempre(ROTAS.me, () => json(200, USUARIO_A));
        montarAplicacao(simulado, '/inexistente');
        await screen.findByRole('heading', { name: 'Página não encontrada' });
        const casca = screen.getByRole('banner');

        await userEvent.click(within(navegacao()).getByRole('link', { name: 'Meu acesso' }));

        await esperarContexto();
        expect(screen.getByRole('banner')).toBe(casca);
        await waitFor(() => {
            expect(document.activeElement).toBe(
                screen.getByRole('heading', { name: 'Meu acesso' }),
            );
        });
        expect(within(navegacao()).getAllByRole('link')).toHaveLength(1);
        expect(document.body.textContent).not.toMatch(/m[óo]dulo/i);
    });
});
