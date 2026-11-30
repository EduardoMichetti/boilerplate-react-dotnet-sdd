import { screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import { adiada, FetchSimulado, json, problema } from '../api/simulacaoFetch';
import {
    contextoDe,
    esperarContexto,
    LOGIN,
    montarAplicacao,
    ROTAS,
    TENANT,
    TOKEN,
    USUARIO_A,
} from '../app/aplicacaoTeste';

function anonimo(): FetchSimulado {
    return new FetchSimulado()
        .sempre(ROTAS.tenant, () => json(200, TENANT))
        .responder(ROTAS.me, problema(401, 'AUTH_REQUIRED'));
}

async function preencher(): Promise<void> {
    await userEvent.type(screen.getByLabelText('Email'), USUARIO_A.email);
    await userEvent.type(screen.getByLabelText('Senha'), 'segredo');
}

describe('TelaEntrada (T202)', () => {
    it('mostra o nome da empresa, desabilita o botão com indicador anunciado e envia uma única vez', async () => {
        const login = adiada();
        const simulado = anonimo()
            .responder(ROTAS.token, json(200, TOKEN))
            .responder(ROTAS.login, login.resposta)
            .responder(ROTAS.me, json(200, USUARIO_A))
            .sempre(ROTAS.contexto, () => json(200, contextoDe(USUARIO_A)));
        montarAplicacao(simulado, '/entrar');
        expect(await screen.findByRole('heading', { name: 'Entrar' })).toBeTruthy();
        expect(screen.getByText(TENANT.displayName)).toBeTruthy();
        await preencher();

        await userEvent.click(screen.getByRole('button', { name: 'Entrar' }));
        await userEvent.keyboard('{Enter}');

        expect(screen.getByRole<HTMLButtonElement>('button', { name: 'Entrar' }).disabled).toBe(
            true,
        );
        expect(screen.getByRole('status').textContent).toContain('Entrando…');
        await waitFor(() => {
            expect(simulado.chamadasDe(ROTAS.login)).toHaveLength(1);
        });

        login.liberar(json(201, LOGIN));
        await esperarContexto();
        expect(simulado.chamadasDe(ROTAS.login)).toHaveLength(1);
        expect(JSON.parse(simulado.chamadasDe(ROTAS.login)[0]?.corpo ?? '{}')).toEqual({
            email: USUARIO_A.email,
            password: 'segredo',
        });
    });

    it('AUTH_INVALID → "Email ou senha inválidos." em role="alert", sem referência', async () => {
        const simulado = anonimo()
            .responder(ROTAS.token, json(200, TOKEN))
            .responder(ROTAS.login, problema(401, 'AUTH_INVALID'));
        montarAplicacao(simulado, '/entrar');
        await screen.findByRole('heading', { name: 'Entrar' });
        await preencher();

        await userEvent.click(screen.getByRole('button', { name: 'Entrar' }));

        await waitFor(() => {
            expect(screen.getByRole('alert').textContent).toBe('Email ou senha inválidos.');
        });
        expect(screen.queryByText(/Referência/)).toBeNull();
        expect(screen.getByRole<HTMLButtonElement>('button', { name: 'Entrar' }).disabled).toBe(
            false,
        );
    });

    it('erro inesperado e indisponibilidade mostram a referência copiável', async () => {
        const simulado = anonimo()
            .responder(ROTAS.token, json(200, TOKEN))
            .responder(ROTAS.login, problema(500, 'INTERNAL_ERROR'));
        montarAplicacao(simulado, '/entrar');
        await screen.findByRole('heading', { name: 'Entrar' });
        await preencher();

        await userEvent.click(screen.getByRole('button', { name: 'Entrar' }));

        await waitFor(() => {
            expect(screen.getByRole('alert').textContent).toContain('Ocorreu um erro inesperado.');
        });
        expect(screen.getByRole('button', { name: 'Copiar referência' })).toBeTruthy();
    });

    it('com sessão válida, /entrar vai para /contexto', async () => {
        const simulado = new FetchSimulado()
            .sempre(ROTAS.tenant, () => json(200, TENANT))
            .responder(ROTAS.me, json(200, USUARIO_A))
            .sempre(ROTAS.contexto, () => json(200, contextoDe(USUARIO_A)));
        montarAplicacao(simulado, '/entrar');

        await esperarContexto();
    });
});
