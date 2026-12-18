import type { ComponentProps } from 'react';
import { juntarClasses } from './classes';

/** Variantes visuais do botão; cada uma é uma classe de `styles/app.css`. */
export type VarianteBotao = 'primaria' | 'secundaria' | 'clara' | 'icone';

const CLASSES: Record<VarianteBotao, string> = {
    primaria: 'botao-primario',
    secundaria: 'botao-secundario',
    clara: 'botao-claro',
    icone: 'botao-icone',
};

interface PropriedadesBotao extends ComponentProps<'button'> {
    variante?: VarianteBotao;
}

/** Botão do kit (D68): `type="button"` por padrão, para nunca enviar formulário sem querer. */
export function Botao({
    variante = 'primaria',
    type = 'button',
    className,
    ...propriedades
}: PropriedadesBotao) {
    return (
        <button
            type={type}
            className={juntarClasses(CLASSES[variante], className)}
            {...propriedades}
        />
    );
}
