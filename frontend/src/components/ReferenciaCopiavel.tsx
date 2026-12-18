import { useState } from 'react';
import { Botao } from './ui/Botao';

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
        <p className="mt-2 flex flex-wrap items-center gap-2 text-sm text-texto-suave">
            <span>
                Referência: <code className="font-mono select-all">{traceId}</code>
            </span>
            <Botao variante="secundaria" onClick={() => void copiar()}>
                Copiar referência
            </Botao>
            {copiada && <span role="status">Referência copiada.</span>}
        </p>
    );
}
