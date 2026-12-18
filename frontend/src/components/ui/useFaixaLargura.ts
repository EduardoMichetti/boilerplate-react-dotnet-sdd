import { useSyncExternalStore } from 'react';

/** Faixas de largura da casca e das telas (G38, D68), nos breakpoints padrão do Tailwind. */
export type FaixaLargura = 'estreita' | 'media' | 'larga';

const CONSULTA_MD = '(min-width: 768px)';
const CONSULTA_LG = '(min-width: 1024px)';

function lerFaixa(): FaixaLargura {
    if (window.matchMedia(CONSULTA_LG).matches) {
        return 'larga';
    }
    return window.matchMedia(CONSULTA_MD).matches ? 'media' : 'estreita';
}

function assinar(aoMudar: () => void): () => void {
    const consultas = [window.matchMedia(CONSULTA_MD), window.matchMedia(CONSULTA_LG)];
    for (const consulta of consultas) {
        consulta.addEventListener('change', aoMudar);
    }
    return () => {
        for (const consulta of consultas) {
            consulta.removeEventListener('change', aoMudar);
        }
    };
}

/**
 * Faixa corrente: ≥ `lg` larga, `md`–`lg` média, < `md` estreita. Lida por `matchMedia`, para
 * que o comportamento (botões, `aria-expanded`) acompanhe as classes responsivas do Tailwind.
 * Tela com variante de celular e de computador escolhe uma por renderização condicional, nunca
 * escondendo a outra por CSS (D68).
 */
export function useFaixaLargura(): FaixaLargura {
    return useSyncExternalStore(assinar, lerFaixa);
}
