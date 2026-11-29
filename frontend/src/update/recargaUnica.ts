/** A navegação atual já é uma recarga (tipo de navegação do navegador, sem marcador gravado). */
export function navegacaoAtualEhRecarga(): boolean {
    const [entrada] = performance.getEntriesByType('navigation') as PerformanceNavigationTiming[];
    return entrada?.type === 'reload';
}

/** Dependências da recarga única. */
export interface OpcoesRecargaUnica {
    /** Em `reautenticando` a recarga perderia o estado preservado. */
    suspensa: () => boolean;
    /** Recarga suspensa: mostrar o aviso de nova versão. */
    aoSuspender: () => void;
    /** Já era recarga: tela de indisponibilidade com "Recarregar" manual. */
    aoImpedir: () => void;
    recarregar?: () => void;
    ehRecarga?: () => boolean;
}

/**
 * Trata `vite:preloadError` (D36, ui.md §6): uma recarga automática somente se a navegação
 * atual não for ela própria uma recarga; suspensa durante a nova entrada. Nada é gravado no
 * armazenamento do navegador. Devolve a função que remove o ouvinte.
 */
export function instalarRecargaUnica(opcoes: OpcoesRecargaUnica): () => void {
    const ehRecarga = opcoes.ehRecarga ?? navegacaoAtualEhRecarga;
    const recarregar =
        opcoes.recarregar ??
        (() => {
            window.location.reload();
        });
    const ouvinte = (evento: Event): void => {
        evento.preventDefault();
        if (opcoes.suspensa()) {
            opcoes.aoSuspender();
        } else if (ehRecarga()) {
            opcoes.aoImpedir();
        } else {
            recarregar();
        }
    };
    window.addEventListener('vite:preloadError', ouvinte);
    return () => {
        window.removeEventListener('vite:preloadError', ouvinte);
    };
}
