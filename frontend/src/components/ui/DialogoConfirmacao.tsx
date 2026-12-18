import { useEffect, useId, useRef, type ReactNode } from 'react';
import { Botao } from './Botao';

interface PropriedadesDialogoAberto {
    titulo: string;
    /** Rótulo da ação confirmada (ex.: "Bloquear"). */
    rotuloConfirmar: string;
    /** Ação em andamento: Esc, "Cancelar" e "Confirmar" ficam bloqueados até terminar. */
    pendente?: boolean;
    aoConfirmar: () => void;
    aoCancelar: () => void;
    /** Consequência da ação, lida com o título. */
    children: ReactNode;
}

interface PropriedadesDialogoConfirmacao extends PropriedadesDialogoAberto {
    aberto: boolean;
}

/**
 * Confirmação de ação (D68), no padrão do diálogo de nova entrada (ADR 0004 §5): `<dialog>` nativo
 * com `showModal()`, título e consequência associados, foco inicial em "Cancelar", Esc cancela e
 * o foco volta ao gatilho ao fechar. Fechado, não fica montado (o estado não sobra para a próxima
 * abertura).
 */
export function DialogoConfirmacao({ aberto, ...propriedades }: PropriedadesDialogoConfirmacao) {
    return aberto ? <DialogoAberto {...propriedades} /> : null;
}

function DialogoAberto({
    titulo,
    rotuloConfirmar,
    pendente = false,
    aoConfirmar,
    aoCancelar,
    children,
}: PropriedadesDialogoAberto) {
    const dialogo = useRef<HTMLDialogElement>(null);
    const botaoCancelar = useRef<HTMLButtonElement>(null);
    const idTitulo = useId();
    const idDescricao = useId();

    useEffect(() => {
        const elemento = dialogo.current;
        const focoAnterior = document.activeElement;
        if (elemento !== null && !elemento.open) {
            elemento.showModal();
        }
        botaoCancelar.current?.focus();
        return () => {
            if (elemento?.open === true) {
                elemento.close();
            }
            if (
                focoAnterior instanceof HTMLElement &&
                focoAnterior.isConnected &&
                focoAnterior !== document.body
            ) {
                focoAnterior.focus();
            }
        };
    }, []);

    return (
        <dialog
            ref={dialogo}
            aria-labelledby={idTitulo}
            aria-describedby={idDescricao}
            className="m-auto w-full max-w-md rounded-lg bg-superficie p-6 text-texto shadow-xl backdrop:bg-sobreposicao/70"
            onCancel={(evento) => {
                evento.preventDefault();
                if (!pendente) {
                    aoCancelar();
                }
            }}
        >
            <h2 id={idTitulo} className="text-xl font-semibold">
                {titulo}
            </h2>
            <div id={idDescricao} className="mt-3">
                {children}
            </div>
            <div className="mt-6 flex flex-wrap justify-end gap-3">
                <Botao
                    ref={botaoCancelar}
                    variante="secundaria"
                    disabled={pendente}
                    onClick={aoCancelar}
                >
                    Cancelar
                </Botao>
                <Botao disabled={pendente} onClick={aoConfirmar}>
                    {rotuloConfirmar}
                </Botao>
            </div>
        </dialog>
    );
}
