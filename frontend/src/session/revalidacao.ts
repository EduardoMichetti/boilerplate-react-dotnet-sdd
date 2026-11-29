import { useCallback, useRef } from 'react';

/**
 * Garante no máximo uma revalidação em andamento (D36): chamadas durante uma execução recebem a
 * mesma promessa. Sem temporizador nem polling.
 */
export function useExecucaoUnica<T>(executar: () => Promise<T>): () => Promise<T> {
    const emAndamento = useRef<Promise<T> | null>(null);
    return useCallback(() => {
        emAndamento.current ??= executar().finally(() => {
            emAndamento.current = null;
        });
        return emAndamento.current;
    }, [executar]);
}

/**
 * Revalida no retorno de foco e de visibilidade da aba (D36). A navegação entre rotas é
 * observada pelo provedor. Devolve a função que remove os ouvintes.
 */
export function ouvirEventosRevalidacao(aoRevalidar: () => void): () => void {
    const aoFocar = (): void => {
        aoRevalidar();
    };
    const aoMudarVisibilidade = (): void => {
        if (document.visibilityState === 'visible') {
            aoRevalidar();
        }
    };
    window.addEventListener('focus', aoFocar);
    document.addEventListener('visibilitychange', aoMudarVisibilidade);
    return () => {
        window.removeEventListener('focus', aoFocar);
        document.removeEventListener('visibilitychange', aoMudarVisibilidade);
    };
}
