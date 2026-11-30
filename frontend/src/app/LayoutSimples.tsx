import { useEffect, useRef, type ReactNode } from 'react';

/**
 * Estados fora da casca (ui.md §2.2): carregando, indisponível, entrada, saída por outra aba e
 * página não encontrada sem sessão. Ao trocar de tela, o foco vai ao título (ui.md §7).
 */
export function LayoutSimples({ chave, children }: { chave: string; children: ReactNode }) {
    const chaveAnterior = useRef(chave);
    useEffect(() => {
        if (chaveAnterior.current === chave) {
            return;
        }
        chaveAnterior.current = chave;
        document.querySelector<HTMLElement>('#conteudo [data-titulo-tela]')?.focus();
    }, [chave]);

    return (
        <main
            id="conteudo"
            tabIndex={-1}
            className="flex min-h-screen flex-col p-4 focus:outline-none md:p-10"
        >
            {children}
        </main>
    );
}
