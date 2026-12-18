import type { ReactNode } from 'react';

/** Ids de ajuda e erro de um campo para `aria-describedby`; `undefined` sem nenhum dos dois. */
export function descricoesCampo(id: string, ajuda: ReactNode, erro: ReactNode): string | undefined {
    const ids: string[] = [];
    if (ajuda !== undefined) {
        ids.push(`${id}-ajuda`);
    }
    if (erro !== undefined) {
        ids.push(`${id}-erro`);
    }
    return ids.length === 0 ? undefined : ids.join(' ');
}

/** Ajuda e erro de um campo do kit, com os ids usados em `aria-describedby`. */
export function AjudaEErro({ id, ajuda, erro }: { id: string; ajuda: ReactNode; erro: ReactNode }) {
    return (
        <>
            {ajuda !== undefined && (
                <p id={`${id}-ajuda`} className="text-sm text-texto-suave">
                    {ajuda}
                </p>
            )}
            {erro !== undefined && (
                <p id={`${id}-erro`} className="text-sm text-perigo-texto">
                    {erro}
                </p>
            )}
        </>
    );
}
