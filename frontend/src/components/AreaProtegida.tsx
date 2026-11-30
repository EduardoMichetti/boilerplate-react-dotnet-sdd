import type { ReactNode } from 'react';

/**
 * Envolve a casca inteira (D35, D39): em `reautenticando` recebe `hidden` + `inert` na mesma
 * renderização em que o diálogo é montado — antes de `showModal()` —, de modo que nenhum dado
 * protegido fique visível, focável ou lido atrás do diálogo. A árvore continua montada (estado
 * da aba preservado em memória).
 */
export function AreaProtegida({
    escondida,
    children,
}: {
    escondida: boolean;
    children: ReactNode;
}) {
    return (
        <div data-area-protegida="" hidden={escondida} inert={escondida} className="min-h-screen">
            {children}
        </div>
    );
}
