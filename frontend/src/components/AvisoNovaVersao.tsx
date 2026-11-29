/** Aviso não modal de nova versão (ui.md §6), sobreposto a qualquer estado. */
export function AvisoNovaVersao({ aoRecarregar }: { aoRecarregar: () => void }) {
    return (
        <div
            role="status"
            className="fixed right-4 bottom-4 left-4 z-50 flex flex-wrap items-center gap-3 rounded-lg bg-slate-900 p-4 text-white shadow-lg sm:left-auto"
        >
            <p>Nova versão disponível</p>
            <button type="button" className="botao-claro" onClick={aoRecarregar}>
                Recarregar
            </button>
        </div>
    );
}
