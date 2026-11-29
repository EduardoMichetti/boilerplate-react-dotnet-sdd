import { useEffect, useRef } from 'react';
import type { ErroApi } from '../api/categoriasErro';
import { FormularioEntrada } from './FormularioEntrada';

interface PropriedadesDialogoNovaEntrada {
    nomeEmpresa: string;
    aoEntrar: (email: string, senha: string) => Promise<ErroApi | null>;
    aoSair: () => void;
}

/**
 * Nova entrada no próprio local (ui.md §4, D35): `<dialog>` nativo com `showModal()` (foco preso,
 * fundo inerte), título associado, Esc bloqueado, campos vazios, foco inicial no email e foco
 * devolvido ao elemento anterior ao fechar. Só fecha por nova entrada ou "Sair".
 */
export function DialogoNovaEntrada({
    nomeEmpresa,
    aoEntrar,
    aoSair,
}: PropriedadesDialogoNovaEntrada) {
    const dialogo = useRef<HTMLDialogElement>(null);

    useEffect(() => {
        const elemento = dialogo.current;
        const focoAnterior = document.activeElement;
        if (elemento !== null && !elemento.open) {
            elemento.showModal();
        }
        document.getElementById('nova-entrada-email')?.focus();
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
            aria-labelledby="nova-entrada-titulo"
            className="m-auto w-full max-w-md rounded-lg p-6 text-slate-900 shadow-xl backdrop:bg-slate-900/70"
            onCancel={(evento) => {
                evento.preventDefault();
            }}
        >
            <h2 id="nova-entrada-titulo" className="text-xl font-semibold">
                Entre novamente
            </h2>
            <p className="mt-1 text-slate-700">{nomeEmpresa}</p>
            <p className="mt-3">Sua sessão foi encerrada. Entre novamente para continuar.</p>
            <div className="mt-4">
                <FormularioEntrada
                    idBase="nova-entrada"
                    aoEnviar={aoEntrar}
                    acoes={
                        <button type="button" className="botao-secundario" onClick={aoSair}>
                            Sair
                        </button>
                    }
                />
            </div>
        </dialog>
    );
}
