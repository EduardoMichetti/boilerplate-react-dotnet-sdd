import { useId, type ReactNode } from 'react';
import { juntarClasses } from './classes';

interface PropriedadesCartao {
    /** Com título, o cartão vira uma região nomeada por ele. */
    titulo?: ReactNode;
    className?: string;
    children: ReactNode;
}

/** Superfície com borda (D68): agrupa conteúdo relacionado numa tela. */
export function Cartao({ titulo, className, children }: PropriedadesCartao) {
    const idTitulo = useId();
    const classes = juntarClasses('rounded-lg border border-borda bg-superficie p-4', className);
    if (titulo === undefined) {
        return <div className={classes}>{children}</div>;
    }
    return (
        <section aria-labelledby={idTitulo} className={classes}>
            <h2 id={idTitulo} className="mb-3 text-lg font-semibold">
                {titulo}
            </h2>
            {children}
        </section>
    );
}
