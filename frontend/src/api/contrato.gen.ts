/**
 * Tipos do contrato HTTP — contrato 2.3.0 (`info.version` de
 * `specs/001-fullstack-foundation/contracts/openapi.json`).
 *
 * Arquivo gerado: não editar. Regenere com `npm run tipos:gerar`
 * (`scripts/gerar-tipos-contrato.mjs`, D52). Só `src/api/tipos.ts` importa este arquivo.
 */

/** Formato: `uuid`. */
export type NonEmptyUuid = string;

export interface AntiforgeryToken {
    requestToken: string;
    headerName: 'X-CSRF-TOKEN';
}

export interface LoginRequest {
    /** Formato: `email`. */
    email: string;
    /** Formato: `password`. */
    password: string;
}

export interface LoginResponse {
    tenantId: NonEmptyUuid;
    /**
     * Teto absoluto da sessão emitida (UTC); nunca estendido pelo uso.
     *
     * Formato: `date-time`.
     */
    expiresAt: string;
    /** Janela de inatividade fixada na emissão: a sessão expira após esse tempo sem requisição autenticada aceita, ou no teto, o que ocorrer primeiro. */
    idleTimeoutMinutes: number;
}

export interface CurrentUser {
    id: NonEmptyUuid;
    tenantId: NonEmptyUuid;
    /** Formato: `email`. */
    email: string;
    displayName: string;
    /**
     * Teto absoluto da sessão corrente (UTC).
     *
     * Formato: `date-time`.
     */
    sessionExpiresAt: string;
    /** Janela de inatividade da sessão corrente, em minutos. */
    sessionIdleTimeoutMinutes: number;
}

export interface TenantSummary {
    id: NonEmptyUuid;
    displayName: string;
}

export interface TenantContext {
    user: CurrentUser;
    tenant: TenantSummary;
    /** Concessões vigentes no tenant e presentes no catálogo efetivo (fundação + módulos compostos), ordenadas por código; concessão inerte é omitida. Nenhuma concessão de outro tenant ou secret. */
    permissions: string[];
    applicationVersion: string;
    /** Módulos compostos no produto, ordenados por id; sempre presente (lista vazia sem módulos). Adicionado na 2.3.0. */
    modules: ComposedModule[];
    /** Mesma lista de permissions, ordenada por code, com a descrição pt-BR declarada em código (D34); sempre presente. A interface usa somente este campo para exibir permissões. Adicionado na 2.3.0. */
    permissionDetails: PermissionDetail[];
}

export interface ComposedModule {
    id: string;
    contracts: {
        id: string;
        majorVersion: number;
    }[];
}

export interface PermissionDetail {
    code: string;
    /** Descrição pt-BR, sem espaços nas pontas nem caracteres de controle. */
    description: string;
}

export interface ProblemDetails {
    /**
     * URI estável, inclusive URN, do tipo de problema.
     *
     * Formato: `uri`.
     */
    type: string;
    title: string;
    status: number;
    detail?: string;
    instance?: string;
    /** Catálogo de plataforma (ADR 0003): estável, nunca reaproveitado nem com significado alterado. As rotas deste contrato emitem somente estes valores. Módulos de negócio estendem com códigos <MODULO>_<REGRA> em português, padrão ^[A-Z][A-Z0-9_]+$, declarados no próprio contrato com status 403/404/409/422. */
    code: 'INPUT_INVALID' | 'CSRF_INVALID' | 'AUTH_INVALID' | 'AUTH_REQUIRED' | 'TENANT_REQUIRED' | 'TENANT_ACCESS_DENIED' | 'TENANT_UNAVAILABLE' | 'SESSION_CONFLICT' | 'NOT_FOUND' | 'DEPENDENCY_UNAVAILABLE' | 'RATE_LIMITED' | 'INTERNAL_ERROR';
    traceId: string;
    /** Somente em 400 INPUT_INVALID. Chave: caminho do campo com nomes JSON em camelCase, sem prefixo $. (ex.: tarefas[0].emailResponsavel), tanto para desserialização quanto para validação; erro do corpo inteiro (JSON malformado, vazio ou raiz incompatível) usa a chave "$" (G17). Mensagens em pt-BR, sem ecoar o valor recebido. */
    errors?: Record<string, string[]>;
}

export interface PublicTenant {
    id: NonEmptyUuid;
    displayName: string;
    /** 32 hexadecimais minúsculos (hash de conteúdo do build da interface servida) ou sem-interface quando não há build (somente Development/Testes). */
    buildId: string;
}

export interface Liveness {
    status: 'alive';
}

export interface Readiness {
    status: 'ready';
}
