import { QueryClient } from '@tanstack/react-query';

/**
 * Fábrica do `QueryClient` único da aba (ADR 0006 §1, revisão de D35): sem retentativa em
 * consultas e mutações (falha na tela com "Tentar novamente" manual; gravação nunca repetida),
 * sem refetch por foco, reconexão ou intervalo (a revalidação por evento é do provedor de
 * sessão, D36) e sem persistência (D36). `networkMode: 'always'`: a chamada sempre vai ao
 * `ClienteApi`, que classifica a falha de rede como indisponibilidade.
 */
export function criarClienteConsultas(): QueryClient {
    return new QueryClient({
        defaultOptions: {
            queries: {
                retry: false,
                refetchOnWindowFocus: false,
                refetchOnReconnect: false,
                refetchInterval: false,
                networkMode: 'always',
            },
            mutations: {
                retry: false,
                networkMode: 'always',
            },
        },
    });
}

/**
 * Relê as consultas ativas depois de revalidar `/me` com a mesma conta ou de restaurar a nova
 * entrada. Uma consulta cuja leitura está pendente no `ClienteApi` não é cancelada nem
 * duplicada (`cancelRefetch: false`): conclui com a única leitura repetida.
 */
export function revalidarConsultasAtivas(clienteConsultas: QueryClient): Promise<void> {
    return clienteConsultas.invalidateQueries({ refetchType: 'active' }, { cancelRefetch: false });
}
