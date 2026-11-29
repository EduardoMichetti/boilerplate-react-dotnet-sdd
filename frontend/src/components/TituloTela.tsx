import type { ReactNode } from 'react';

/** Título da tela: recebe o foco ao trocar de tela (ui.md §7). */
export function TituloTela({ children }: { children: ReactNode }) {
    return (
        <h1 tabIndex={-1} data-titulo-tela="" className="text-2xl font-semibold focus:outline-none">
            {children}
        </h1>
    );
}
