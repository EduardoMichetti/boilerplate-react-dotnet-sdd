import { useQuery } from '@tanstack/react-query';
import { useClienteApi } from './contextoClienteApi';

/** Chave da consulta de `/context`: começa pelo dono (`foundation`, ADR 0006 §1). */
export const CHAVE_CONTEXTO = ['foundation', 'context'] as const;

/**
 * `GET /api/v1/context` pela TanStack Query sobre o `ClienteApi`. 200 → `autenticado`, 403 →
 * `semPermissaoContexto` (data-model §9); 401 deixa a leitura pendente até a nova entrada.
 * `/tenant` e `/me` ficam no provedor de sessão.
 */
export function useContextoAcesso() {
    const cliente = useClienteApi();
    return useQuery({
        queryKey: CHAVE_CONTEXTO,
        queryFn: ({ signal }) => cliente.obterContexto(signal),
    });
}
