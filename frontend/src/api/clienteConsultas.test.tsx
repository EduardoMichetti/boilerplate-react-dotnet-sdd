import { QueryClientProvider, useMutation, type QueryClient } from '@tanstack/react-query';
import { act, render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { vigiarArmazenamento } from '../preparacaoTestes';
import { ClienteApi } from './ClienteApi';
import { criarClienteConsultas, revalidarConsultasAtivas } from './clienteConsultas';
import { CHAVE_CONTEXTO, useContextoAcesso } from './consultasFundacao';
import { ProvedorClienteApi, useClienteApi } from './contextoClienteApi';
import { ErroGravacaoNaoEnviada } from './ErroGravacaoNaoEnviada';
import { FetchSimulado, json, problema } from './simulacaoFetch';

const CONTEXTO = {
    user: { id: 'u1', displayName: 'Maria' },
    tenant: { id: 't', displayName: 'Empresa' },
    permissions: ['foundation.context.read'],
    permissionDetails: [
        { code: 'foundation.context.read', description: 'Consultar o próprio contexto de acesso' },
    ],
    modules: [],
    applicationVersion: '1',
};
const ROTA_CONTEXTO = 'GET /api/v1/context';

function LeituraContexto() {
    const consulta = useContextoAcesso();
    if (consulta.isPending) {
        return <p>pendente</p>;
    }
    if (consulta.isError) {
        return (
            <div>
                <p role="alert">erro</p>
                <button type="button" onClick={() => void consulta.refetch()}>
                    Tentar novamente
                </button>
            </div>
        );
    }
    return <p>conta {consulta.data.user.displayName}</p>;
}

function GravacaoSintetica() {
    const cliente = useClienteApi();
    const mutacao = useMutation({
        mutationFn: () =>
            cliente.requisitar('POST', '/api/v1/modules/teste-sintetico/gravar', {
                corpo: { a: 1 },
            }),
    });
    return (
        <div>
            <button
                type="button"
                onClick={() => {
                    mutacao.mutate();
                }}
            >
                Gravar
            </button>
            {mutacao.isError && <p role="alert">{mutacao.error.message}</p>}
        </div>
    );
}

function montar(
    simulado: FetchSimulado,
    conteudo: React.ReactNode,
    modo: 'autenticado' | 'semSessao' = 'autenticado',
) {
    const cliente = new ClienteApi({ fetch: simulado.fetch });
    cliente.definirTenant('t');
    cliente.definirModo(modo);
    cliente.definirOuvinte({ aoSessaoEncerrada: vi.fn(), aoEmpresaIndisponivel: vi.fn() });
    const clienteConsultas = criarClienteConsultas();
    render(
        <QueryClientProvider client={clienteConsultas}>
            <ProvedorClienteApi cliente={cliente}>{conteudo}</ProvedorClienteApi>
        </QueryClientProvider>,
    );
    return { cliente, clienteConsultas };
}

describe('QueryClient da aba (T220, ADR 0006 §1)', () => {
    let armazenamento: string[];
    let clienteConsultas: QueryClient | undefined;

    beforeEach(() => {
        armazenamento = vigiarArmazenamento();
    });

    afterEach(() => {
        clienteConsultas?.clear();
        expect(armazenamento).toEqual([]);
    });

    it('retry: false em consultas e mutações', () => {
        clienteConsultas = criarClienteConsultas();
        const padroes = clienteConsultas.getDefaultOptions();
        expect(padroes.queries?.retry).toBe(false);
        expect(padroes.mutations?.retry).toBe(false);
        expect(padroes.queries?.refetchOnWindowFocus).toBe(false);
        expect(padroes.queries?.refetchOnReconnect).toBe(false);
        expect(padroes.queries?.refetchInterval).toBe(false);
    });

    it('uma falha → uma chamada, erro na tela e "Tentar novamente" manual', async () => {
        const simulado = new FetchSimulado().responder(
            ROTA_CONTEXTO,
            problema(503, 'DEPENDENCY_UNAVAILABLE'),
            json(200, CONTEXTO),
        );
        ({ clienteConsultas } = montar(simulado, <LeituraContexto />));

        expect((await screen.findByRole('alert')).textContent).toContain('erro');
        expect(simulado.chamadasDe(ROTA_CONTEXTO)).toHaveLength(1);

        await userEvent.click(screen.getByRole('button', { name: 'Tentar novamente' }));

        expect(await screen.findByText('conta Maria')).toBeTruthy();
        expect(simulado.chamadasDe(ROTA_CONTEXTO)).toHaveLength(2);
    });

    it('nenhum refetch por focus, visibilitychange, online ou intervalo', async () => {
        const simulado = new FetchSimulado().sempre(ROTA_CONTEXTO, () => json(200, CONTEXTO));
        ({ clienteConsultas } = montar(simulado, <LeituraContexto />));
        await screen.findByText('conta Maria');

        act(() => {
            window.dispatchEvent(new Event('focus'));
            document.dispatchEvent(new Event('visibilitychange'));
            window.dispatchEvent(new Event('online'));
        });
        await new Promise((resolver) => setTimeout(resolver, 50));

        expect(simulado.chamadasDe(ROTA_CONTEXTO)).toHaveLength(1);
    });

    it('leitura negada por 401 fica pendente na Query e conclui após a mesma conta, com um único GET repetido', async () => {
        const simulado = new FetchSimulado().responder(
            ROTA_CONTEXTO,
            problema(401, 'AUTH_REQUIRED'),
            json(200, CONTEXTO),
        );
        const montado = montar(simulado, <LeituraContexto />);
        clienteConsultas = montado.clienteConsultas;
        await waitFor(() => {
            expect(simulado.chamadasDe(ROTA_CONTEXTO)).toHaveLength(1);
        });
        await new Promise((resolver) => setTimeout(resolver, 20));

        expect(screen.getByText('pendente')).toBeTruthy();
        expect(screen.queryByRole('alert')).toBeNull();
        expect(clienteConsultas.getQueryState(CHAVE_CONTEXTO)?.fetchStatus).toBe('fetching');

        // Restauração pela mesma conta (como faz o provedor de sessão).
        await act(async () => {
            montado.cliente.definirModo('autenticado');
            montado.cliente.repetirPendentes();
            await revalidarConsultasAtivas(montado.clienteConsultas);
        });

        expect(await screen.findByText('conta Maria')).toBeTruthy();
        expect(simulado.chamadasDe(ROTA_CONTEXTO)).toHaveLength(2);
    });

    it('mutação sintética negada por 401 falha com ErroGravacaoNaoEnviada e não é repetida', async () => {
        const simulado = new FetchSimulado().responder(
            'POST /api/v1/modules/teste-sintetico/gravar',
            problema(401, 'AUTH_REQUIRED'),
        );
        const montado = montar(simulado, <GravacaoSintetica />);
        clienteConsultas = montado.clienteConsultas;

        await userEvent.click(screen.getByRole('button', { name: 'Gravar' }));

        expect((await screen.findByRole('alert')).textContent).toContain(
            new ErroGravacaoNaoEnviada().message,
        );
        act(() => {
            montado.cliente.definirModo('autenticado');
            montado.cliente.repetirPendentes();
        });
        await revalidarConsultasAtivas(montado.clienteConsultas);
        expect(simulado.chamadasDe('POST /api/v1/modules/teste-sintetico/gravar')).toHaveLength(1);
    });

    it('clear() na troca de conta remove os dados da conta anterior', async () => {
        const simulado = new FetchSimulado().sempre(ROTA_CONTEXTO, () => json(200, CONTEXTO));
        ({ clienteConsultas } = montar(simulado, <LeituraContexto />));
        await screen.findByText('conta Maria');
        expect(clienteConsultas.getQueryData(CHAVE_CONTEXTO)).toBeDefined();

        clienteConsultas.clear();

        expect(clienteConsultas.getQueryData(CHAVE_CONTEXTO)).toBeUndefined();
        expect(clienteConsultas.getQueryCache().getAll()).toHaveLength(0);
    });

    it('chaves começam pelo dono', () => {
        expect(CHAVE_CONTEXTO[0]).toBe('foundation');
    });
});
