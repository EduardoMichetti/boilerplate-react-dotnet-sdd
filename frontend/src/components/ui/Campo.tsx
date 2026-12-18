import type { InputHTMLAttributes, ReactNode } from 'react';
import { AjudaEErro, descricoesCampo } from './AjudaEErro';
import { juntarClasses } from './classes';

interface PropriedadesCampo extends Omit<InputHTMLAttributes<HTMLInputElement>, 'id'> {
    id: string;
    rotulo: ReactNode;
    /** Texto de ajuda abaixo do campo, ligado por `aria-describedby`. */
    ajuda?: ReactNode;
    /** Mensagem de erro do campo: liga `aria-describedby` e marca `aria-invalid`. */
    erro?: ReactNode;
}

/**
 * Campo de texto com rótulo visível (D68). Ajuda e erro são anunciados com o campo; sem eles, o
 * campo não recebe `aria-describedby` nem `aria-invalid`.
 */
export function Campo({ id, rotulo, ajuda, erro, className, ...propriedades }: PropriedadesCampo) {
    return (
        <div className="flex flex-col gap-1">
            <label htmlFor={id} className="font-medium">
                {rotulo}
            </label>
            <input
                id={id}
                className={juntarClasses('campo', className)}
                aria-describedby={descricoesCampo(id, ajuda, erro)}
                aria-invalid={erro === undefined ? undefined : true}
                {...propriedades}
            />
            <AjudaEErro id={id} ajuda={ajuda} erro={erro} />
        </div>
    );
}
