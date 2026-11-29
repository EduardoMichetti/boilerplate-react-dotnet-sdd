import { screen, within } from '@testing-library/react';
import { describe, expect, it, vi } from 'vitest';
import { FetchSimulado, json } from '../api/simulacaoFetch';
import {
    contextoDe,
    esperarContexto,
    montarAplicacao,
    ROTAS,
    TENANT,
    USUARIO_A,
} from '../app/aplicacaoTeste';

describe('TelaContexto (T202)', () => {
    it('conta, empresa, validade e permissões na ordem de permissionDetails, sem botão Sair próprio', async () => {
        vi.useFakeTimers({ toFake: ['Date'] });
        vi.setSystemTime(new Date('2026-11-24T15:00:00Z'));
        const contexto = {
            ...contextoDe(USUARIO_A),
            permissions: ['foundation.context.read', 'teste-sintetico.eco.ler'],
            permissionDetails: [
                { code: 'teste-sintetico.eco.ler', description: 'Ler o eco sintético de teste' },
                {
                    code: 'foundation.context.read',
                    description: 'Consultar o próprio contexto de acesso',
                },
            ],
        };
        const simulado = new FetchSimulado()
            .sempre(ROTAS.tenant, () => json(200, TENANT))
            .responder(ROTAS.me, json(200, USUARIO_A))
            .sempre(ROTAS.contexto, () => json(200, contexto));
        montarAplicacao(simulado);
        await esperarContexto();

        const principal = screen.getByRole('main');
        expect(within(principal).getByText(TENANT.displayName)).toBeTruthy();
        expect(
            within(principal).getByText('Sessão válida até 18:35, ou após 30 min sem uso.'),
        ).toBeTruthy();
        const itens = within(principal)
            .getAllByRole('listitem')
            .map((item) => item.textContent);
        expect(itens).toEqual([
            'Ler o eco sintético de teste — teste-sintetico.eco.ler',
            'Consultar o próprio contexto de acesso — foundation.context.read',
        ]);
        expect(within(principal).queryByRole('button', { name: 'Sair' })).toBeNull();
        expect(screen.getByRole('banner').textContent).toContain('Sair');
    });
});
