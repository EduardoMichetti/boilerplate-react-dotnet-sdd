import { useState } from 'react';

/** Referência (`traceId`) que o usuário pode copiar para o suporte (ui.md §3). */
export function ReferenciaCopiavel({ traceId }: { traceId: string }) {
    const [copiada, definirCopiada] = useState(false);

    const copiar = async (): Promise<void> => {
        try {
            await navigator.clipboard.writeText(traceId);
            definirCopiada(true);
        } catch {
            definirCopiada(false);
        }
    };

    return (
        <p className="mt-2 flex flex-wrap items-center gap-2 text-sm text-slate-700">
            <span>
                Referência: <code className="font-mono select-all">{traceId}</code>
            </span>
            <button type="button" className="botao-secundario" onClick={() => void copiar()}>
                Copiar referência
            </button>
            {copiada && <span role="status">Referência copiada.</span>}
        </p>
    );
}
