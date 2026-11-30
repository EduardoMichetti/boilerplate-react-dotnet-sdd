import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter } from 'react-router';
import { describe, expect, it, vi } from 'vitest';
import { FetchSimulado, json, problema } from '../api/simulacaoFetch';
import { montarAplicacao, ROTAS, TENANT, USUARIO_A } from '../app/aplicacaoTeste';
import { PaginaNaoEncontrada } from './PaginaNaoEncontrada';
import { TelaEmpresaIndisponivel } from './TelaEmpresaIndisponivel';
import { TelaIndisponivel } from './TelaIndisponivel';

describe('telas de estado (T202)', () => {
    it('TelaSemPermissaoContexto: conta, empresa e aviso', async () => {
        const simulado = new FetchSimulado()
            .sempre(ROTAS.tenant, () => json(200, TENANT))
            .responder(ROTAS.me, json(200, USUARIO_A))
            .responder(ROTAS.contexto, problema(403, 'TENANT_ACCESS_DENIED'));
        montarAplicacao(simulado);

        expect(
            await screen.findByText('Sua conta não tem permissão para ver o contexto de acesso.'),
        ).toBeTruthy();
        expect(screen.getByText(`${USUARIO_A.displayName} (${USUARIO_A.email})`)).toBeTruthy();
        expect(screen.getByRole('main').textContent).toContain(TENANT.displayName);
    });

    it('TelaEmpresaIndisponivel', () => {
        render(<TelaEmpresaIndisponivel />);
        expect(screen.getByRole('heading', { name: 'Empresa indisponível' })).toBeTruthy();
        expect(screen.getByText('Empresa indisponível no momento.')).toBeTruthy();
    });

    it('TelaIndisponivel: referência copiável e "Tentar novamente" manual, uma carga por clique', async () => {
        const tentar = vi.fn();
        const copiar = vi.fn(() => Promise.resolve());
        Object.defineProperty(navigator, 'clipboard', {
            configurable: true,
            value: { writeText: copiar },
        });
        render(
            <TelaIndisponivel
                traceId="abc123"
                recarregar={false}
                aoTentarNovamente={tentar}
                aoRecarregar={vi.fn()}
            />,
        );

        expect(screen.getByText('abc123')).toBeTruthy();
        await userEvent.click(screen.getByRole('button', { name: 'Copiar referência' }));
        expect(copiar).toHaveBeenCalledWith('abc123');
        expect(tentar).not.toHaveBeenCalled();

        await userEvent.click(screen.getByRole('button', { name: 'Tentar novamente' }));
        expect(tentar).toHaveBeenCalledTimes(1);
        await userEvent.click(screen.getByRole('button', { name: 'Tentar novamente' }));
        expect(tentar).toHaveBeenCalledTimes(2);
    });

    it('TelaIndisponivel após falha de recurso: "Recarregar" manual', async () => {
        const recarregar = vi.fn();
        render(
            <TelaIndisponivel recarregar aoTentarNovamente={vi.fn()} aoRecarregar={recarregar} />,
        );
        await userEvent.click(screen.getByRole('button', { name: 'Recarregar' }));
        expect(recarregar).toHaveBeenCalledTimes(1);
        expect(screen.queryByRole('button', { name: 'Tentar novamente' })).toBeNull();
    });

    it.each([
        [true, '/contexto'],
        [false, '/entrar'],
    ])('PaginaNaoEncontrada com sessão=%s aponta para %s', (comSessao, destino) => {
        render(
            <MemoryRouter>
                <PaginaNaoEncontrada comSessao={comSessao} />
            </MemoryRouter>,
        );
        expect(screen.getByRole('heading', { name: 'Página não encontrada' })).toBeTruthy();
        expect(screen.getByRole('link').getAttribute('href')).toBe(destino);
    });
});
