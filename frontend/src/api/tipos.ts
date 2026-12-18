/**
 * Tipos das operações usadas pela interface. Os esquemas vêm de `contrato.gen.ts`, gerado a
 * partir de `specs/001-fullstack-foundation/contracts/openapi.json` por
 * `scripts/gerar-tipos-contrato.mjs` (D52, ADR 0006 §2): a cada promoção do contrato, rode
 * `npm run tipos:gerar`; o `tipos:verificar` do CI acusa o arquivo desatualizado.
 *
 * Este é o único arquivo que importa `contrato.gen.ts` (lint). Aqui ficam só os apelidos e os
 * tipos derivados que a interface usa e o contrato não nomeia.
 */
import type { ComposedModule, ProblemDetails } from './contrato.gen';

export type {
    AntiforgeryToken,
    ComposedModule,
    CurrentUser,
    LoginRequest,
    LoginResponse,
    PermissionDetail,
    ProblemDetails,
    PublicTenant,
    TenantContext,
    TenantSummary,
} from './contrato.gen';

/** Contrato publicado por um módulo composto (item inline de `ComposedModule.contracts`). */
export type ComposedModuleContract = ComposedModule['contracts'][number];

/** Códigos de `ProblemDetails.code`. */
export type CodigoProblema = ProblemDetails['code'];
