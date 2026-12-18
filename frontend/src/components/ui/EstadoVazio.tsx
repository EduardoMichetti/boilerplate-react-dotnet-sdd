import type { ReactNode } from 'react';

interface PropriedadesEstadoVazio {
    titulo: string;
    /** Explicação curta do porquê e do que fazer. */
    children?: ReactNode;
    /** Ação que resolve o estado (ex.: limpar a busca). */
    acao?: ReactNode;
}

/** Estado vazio de lista ou busca (D68). Erro de consulta nunca vira estado vazio. */
export function EstadoVazio({ titulo, children, acao }: PropriedadesEstadoVazio) {
    return (
        <div className="flex flex-col items-start gap-2 rounded-lg border border-borda bg-superficie p-6">
            <p className="font-semibold">{titulo}</p>
            {children !== undefined && <p className="text-texto-suave">{children}</p>}
            {acao}
        </div>
    );
}
