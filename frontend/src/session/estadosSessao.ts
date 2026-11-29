import type { CurrentUser, PublicTenant } from '../api/tipos';

/** Aviso exibido na tela de entrada. */
export type AvisoEntrada = 'saidaOutraAba' | 'sessaoEncerrada';

/**
 * Estado da aba comandado pelo provedor de sessão (data-model §9). `autenticado` e
 * `semPermissaoContexto` compartilham o estado `autenticado` do provedor e são distinguidos pela
 * consulta `['foundation', 'context']` (200/403, revisão de D35) — ver {@link distinguirAutenticado}.
 */
export type EstadoSessao =
    | { tipo: 'carregando' }
    | { tipo: 'indisponivel'; traceId?: string | undefined; recarregar: boolean }
    | { tipo: 'anonimo'; tenant: PublicTenant; aviso?: AvisoEntrada | undefined }
    | { tipo: 'autenticado'; tenant: PublicTenant; usuario: CurrentUser }
    | { tipo: 'reautenticando'; tenant: PublicTenant; usuario: CurrentUser }
    | { tipo: 'empresaIndisponivel'; tenant: PublicTenant };

export type TipoEstadoSessao = EstadoSessao['tipo'];

/** Eventos que movem a máquina. */
export type EventoSessao =
    | { tipo: 'carregar' }
    | { tipo: 'falhaCarga'; traceId?: string | undefined }
    /** Arquivo da interface não carregou numa navegação que já era recarga (D36). */
    | { tipo: 'falhaRecurso' }
    | { tipo: 'semSessao'; tenant: PublicTenant; aviso?: AvisoEntrada | undefined }
    | { tipo: 'sessaoAberta'; tenant: PublicTenant; usuario: CurrentUser }
    | { tipo: 'sessaoEncerrada' }
    | { tipo: 'sessaoRestaurada'; usuario: CurrentUser }
    | { tipo: 'usuarioRevalidado'; usuario: CurrentUser }
    | { tipo: 'empresaIndisponivel'; tenant?: PublicTenant | undefined }
    | { tipo: 'tenantAtualizado'; tenant: PublicTenant };

/** Saídas permitidas de cada estado (data-model §9). */
export const TRANSICOES: Readonly<Record<TipoEstadoSessao, readonly TipoEstadoSessao[]>> = {
    carregando: ['indisponivel', 'anonimo', 'autenticado', 'empresaIndisponivel'],
    indisponivel: ['carregando'],
    anonimo: ['carregando', 'autenticado', 'empresaIndisponivel', 'indisponivel'],
    autenticado: ['anonimo', 'reautenticando', 'empresaIndisponivel', 'indisponivel'],
    reautenticando: ['autenticado', 'anonimo', 'empresaIndisponivel'],
    empresaIndisponivel: ['anonimo', 'reautenticando', 'indisponivel'],
};

function tenantDe(estado: EstadoSessao): PublicTenant | undefined {
    return 'tenant' in estado ? estado.tenant : undefined;
}

function destino(estado: EstadoSessao, evento: EventoSessao): EstadoSessao | null {
    switch (evento.tipo) {
        case 'carregar':
            return { tipo: 'carregando' };
        case 'falhaCarga':
            return { tipo: 'indisponivel', traceId: evento.traceId, recarregar: false };
        case 'falhaRecurso':
            return { tipo: 'indisponivel', recarregar: true };
        case 'semSessao':
            return { tipo: 'anonimo', tenant: evento.tenant, aviso: evento.aviso };
        case 'sessaoAberta':
            return { tipo: 'autenticado', tenant: evento.tenant, usuario: evento.usuario };
        case 'sessaoEncerrada':
            return estado.tipo === 'autenticado'
                ? { tipo: 'reautenticando', tenant: estado.tenant, usuario: estado.usuario }
                : null;
        case 'sessaoRestaurada':
            return estado.tipo === 'reautenticando'
                ? { tipo: 'autenticado', tenant: estado.tenant, usuario: evento.usuario }
                : null;
        case 'usuarioRevalidado':
            return estado.tipo === 'autenticado' ? { ...estado, usuario: evento.usuario } : null;
        case 'empresaIndisponivel': {
            const tenant = evento.tenant ?? tenantDe(estado);
            return tenant === undefined ? null : { tipo: 'empresaIndisponivel', tenant };
        }
        case 'tenantAtualizado':
            return 'tenant' in estado ? { ...estado, tenant: evento.tenant } : null;
    }
}

/**
 * Aplica um evento. Transição fora da tabela {@link TRANSICOES} é ignorada (o estado não muda);
 * eventos que só atualizam dados mantêm o tipo do estado.
 */
export function transicionar(estado: EstadoSessao, evento: EventoSessao): EstadoSessao {
    const proximo = destino(estado, evento);
    if (proximo === null) {
        return estado;
    }
    if (proximo.tipo === estado.tipo) {
        return evento.tipo === 'carregar' || evento.tipo === 'falhaCarga' ? estado : proximo;
    }
    return TRANSICOES[estado.tipo].includes(proximo.tipo) ? proximo : estado;
}

/** Exibição dos estados autenticados pelo resultado da consulta de `/context`. */
export function distinguirAutenticado(
    resultadoContexto: 'sucesso' | 'semPermissao',
): 'autenticado' | 'semPermissaoContexto' {
    return resultadoContexto === 'sucesso' ? 'autenticado' : 'semPermissaoContexto';
}

/** O estado tem sessão aberta (chamadas tratadas como de aba autenticada). */
export function temSessao(estado: EstadoSessao): boolean {
    return (
        estado.tipo === 'autenticado' ||
        estado.tipo === 'reautenticando' ||
        estado.tipo === 'empresaIndisponivel'
    );
}
