/**
 * Tipos das operações da fundação usadas pela interface, escritos à mão a partir de
 * `specs/001-fullstack-foundation/contracts/openapi.json` — **contrato 2.3.0** (`info.version`).
 *
 * O gerador de tipos a partir do OpenAPI está adiado (ADR 0006 §2, G37): atualize este
 * cabeçalho e os tipos a cada promoção do contrato. Divergências são pegas pelos E2E contra a
 * API real e pelos testes de contrato do backend.
 */

/** `GET /api/v1/tenant` (anônimo). */
export interface PublicTenant {
    id: string;
    displayName: string;
    buildId: string;
}

/** `GET /api/v1/antiforgery-token`. */
export interface AntiforgeryToken {
    requestToken: string;
    headerName: 'X-CSRF-TOKEN';
}

/** Corpo de `POST /api/v1/sessions`. */
export interface LoginRequest {
    email: string;
    password: string;
}

/** `POST /api/v1/sessions` 201. */
export interface LoginResponse {
    tenantId: string;
    expiresAt: string;
    idleTimeoutMinutes: number;
}

/** `GET /api/v1/me` e `TenantContext.user`. */
export interface CurrentUser {
    id: string;
    tenantId: string;
    email: string;
    displayName: string;
    /** Teto absoluto da sessão (UTC). */
    sessionExpiresAt: string;
    /** Janela de inatividade da sessão, em minutos. */
    sessionIdleTimeoutMinutes: number;
}

/** Empresa corrente em `TenantContext.tenant`. */
export interface TenantSummary {
    id: string;
    displayName: string;
}

/** Contrato publicado por um módulo composto. */
export interface ComposedModuleContract {
    id: string;
    majorVersion: number;
}

/** Módulo composto anunciado em `TenantContext.modules`. */
export interface ComposedModule {
    id: string;
    contracts: ComposedModuleContract[];
}

/** Permissão efetiva com descrição pt-BR (D34). */
export interface PermissionDetail {
    code: string;
    description: string;
}

/** `GET /api/v1/context` 200. */
export interface TenantContext {
    user: CurrentUser;
    tenant: TenantSummary;
    permissions: string[];
    applicationVersion: string;
    modules: ComposedModule[];
    permissionDetails: PermissionDetail[];
}

/** Códigos de `ProblemDetails.code`. */
export type CodigoProblema =
    | 'INPUT_INVALID'
    | 'CSRF_INVALID'
    | 'AUTH_INVALID'
    | 'AUTH_REQUIRED'
    | 'TENANT_REQUIRED'
    | 'TENANT_ACCESS_DENIED'
    | 'TENANT_UNAVAILABLE'
    | 'SESSION_CONFLICT'
    | 'NOT_FOUND'
    | 'DEPENDENCY_UNAVAILABLE'
    | 'RATE_LIMITED'
    | 'INTERNAL_ERROR';

/** Resposta de erro (`application/problem+json`). */
export interface ProblemDetails {
    type: string;
    title: string;
    status: number;
    detail?: string;
    instance?: string;
    code: CodigoProblema;
    traceId: string;
    errors?: Record<string, string[]>;
}
