// Apoio dos testes de componente da aplicação inteira: `fetch` simulado, roteador em memória,
// `BroadcastChannel` falso e dados sintéticos. Só os testes importam este arquivo.
import type { QueryClient } from '@tanstack/react-query';
import { render, screen } from '@testing-library/react';
import { MemoryRouter, useLocation } from 'react-router';
import { vi } from 'vitest';
import { ClienteApi } from '../api/ClienteApi';
import { criarClienteConsultas } from '../api/clienteConsultas';
import { FetchSimulado, json } from '../api/simulacaoFetch';
import type { CurrentUser, PublicTenant, TenantContext } from '../api/tipos';
import { Aplicacao } from './App';

export const TENANT: PublicTenant = {
    id: '0190a8b2-1111-7000-8000-000000000001',
    displayName: 'Empresa Exemplo',
    buildId: 'teste',
};

/** Teto às 18:35 em America/Sao_Paulo (21:35 UTC). */
export const USUARIO_A: CurrentUser = {
    id: '0190a8b2-aaaa-7000-8000-00000000000a',
    tenantId: TENANT.id,
    email: 'maria@exemplo.com',
    displayName: 'Maria Silva',
    sessionExpiresAt: '2026-11-24T21:35:00Z',
    sessionIdleTimeoutMinutes: 30,
};

export const USUARIO_B: CurrentUser = {
    ...USUARIO_A,
    id: '0190a8b2-bbbb-7000-8000-00000000000b',
    email: 'joao@exemplo.com',
    displayName: 'João Souza',
};

export function contextoDe(usuario: CurrentUser): TenantContext {
    return {
        user: usuario,
        tenant: { id: TENANT.id, displayName: TENANT.displayName },
        permissions: ['foundation.context.read'],
        applicationVersion: '1.0.0',
        modules: [],
        permissionDetails: [
            {
                code: 'foundation.context.read',
                description: 'Consultar o próprio contexto de acesso',
            },
        ],
    };
}

export const TOKEN = { requestToken: 'token-csrf', headerName: 'X-CSRF-TOKEN' };
export const LOGIN = {
    tenantId: TENANT.id,
    expiresAt: USUARIO_A.sessionExpiresAt,
    idleTimeoutMinutes: 30,
};

export const ROTAS = {
    tenant: 'GET /api/v1/tenant',
    me: 'GET /api/v1/me',
    contexto: 'GET /api/v1/context',
    token: 'GET /api/v1/antiforgery-token',
    login: 'POST /api/v1/sessions',
    logout: 'DELETE /api/v1/sessions/current',
} as const;

/** `BroadcastChannel` falso: registra mensagens enviadas e permite simular as recebidas. */
export class CanalFalso {
    static readonly instancias: CanalFalso[] = [];
    static readonly enviadas: unknown[] = [];
    onmessage: ((evento: MessageEvent<unknown>) => void) | null = null;
    fechado = false;

    constructor(readonly nome: string) {
        CanalFalso.instancias.push(this);
    }

    postMessage(mensagem: unknown): void {
        CanalFalso.enviadas.push(mensagem);
    }

    close(): void {
        this.fechado = true;
    }

    /** Entrega uma mensagem vinda de outra aba às instâncias abertas. */
    static receber(mensagem: unknown): void {
        for (const canal of CanalFalso.instancias.filter((c) => !c.fechado)) {
            canal.onmessage?.(new MessageEvent('message', { data: mensagem }));
        }
    }

    static limpar(): void {
        CanalFalso.instancias.length = 0;
        CanalFalso.enviadas.length = 0;
    }
}

function SondaLocal() {
    const { pathname } = useLocation();
    return (
        <output data-testid="local" hidden>
            {pathname}
        </output>
    );
}

/** Caminho atual do roteador em memória. */
export function caminhoAtual(): string {
    return screen.getByTestId('local').textContent;
}

/** Sessão aberta da conta A, com `/context` 200 sempre. */
export function simularSessaoA(simulado: FetchSimulado = new FetchSimulado()): FetchSimulado {
    return simulado
        .sempre(ROTAS.tenant, () => json(200, TENANT))
        .responder(ROTAS.me, json(200, USUARIO_A))
        .sempre(ROTAS.contexto, () => json(200, contextoDe(USUARIO_A)));
}

/** Monta a aplicação inteira em `caminho`. */
export function montarAplicacao(simulado: FetchSimulado, caminho = '/contexto') {
    CanalFalso.limpar();
    vi.stubGlobal('BroadcastChannel', CanalFalso);
    const cliente = new ClienteApi({ fetch: simulado.fetch });
    const clienteConsultas: QueryClient = criarClienteConsultas();
    const resultado = render(
        <MemoryRouter initialEntries={[caminho]}>
            <Aplicacao cliente={cliente} clienteConsultas={clienteConsultas} />
            <SondaLocal />
        </MemoryRouter>,
    );
    return { ...resultado, cliente, clienteConsultas, simulado };
}

/** Espera a tela de contexto da conta. */
export async function esperarContexto(usuario: CurrentUser = USUARIO_A): Promise<void> {
    await screen.findByText(`${usuario.displayName} (${usuario.email})`);
}
