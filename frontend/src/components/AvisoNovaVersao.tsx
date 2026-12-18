import { Botao } from './ui/Botao';

/** Aviso não modal de nova versão (ui.md §6), sobreposto a qualquer estado. */
export function AvisoNovaVersao({ aoRecarregar }: { aoRecarregar: () => void }) {
    return (
        <div
            role="status"
            className="fixed right-4 bottom-4 left-4 z-50 flex flex-wrap items-center gap-3 rounded-lg bg-inverso p-4 text-texto-inverso shadow-lg sm:left-auto"
        >
            <p>Nova versão disponível</p>
            <Botao variante="clara" onClick={aoRecarregar}>
                Recarregar
            </Botao>
        </div>
    );
}
