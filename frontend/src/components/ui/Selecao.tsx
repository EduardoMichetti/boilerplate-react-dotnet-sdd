import type { ReactNode, SelectHTMLAttributes } from 'react';
import { AjudaEErro, descricoesCampo } from './AjudaEErro';
import { juntarClasses } from './classes';

/** Opção de uma `Selecao`: valor enviado e rótulo visível. */
export interface OpcaoSelecao {
    valor: string;
    rotulo: string;
}

interface PropriedadesSelecao extends Omit<SelectHTMLAttributes<HTMLSelectElement>, 'id'> {
    id: string;
    rotulo: ReactNode;
    opcoes: readonly OpcaoSelecao[];
    ajuda?: ReactNode;
    erro?: ReactNode;
}

/** Seleção com `<select>` nativo e rótulo visível (D68; o `select` do Base UI é vetado, D56). */
export function Selecao({
    id,
    rotulo,
    opcoes,
    ajuda,
    erro,
    className,
    ...propriedades
}: PropriedadesSelecao) {
    return (
        <div className="flex flex-col gap-1">
            <label htmlFor={id} className="font-medium">
                {rotulo}
            </label>
            <select
                id={id}
                className={juntarClasses('campo', className)}
                aria-describedby={descricoesCampo(id, ajuda, erro)}
                aria-invalid={erro === undefined ? undefined : true}
                {...propriedades}
            >
                {opcoes.map((opcao) => (
                    <option key={opcao.valor} value={opcao.valor}>
                        {opcao.rotulo}
                    </option>
                ))}
            </select>
            <AjudaEErro id={id} ajuda={ajuda} erro={erro} />
        </div>
    );
}
