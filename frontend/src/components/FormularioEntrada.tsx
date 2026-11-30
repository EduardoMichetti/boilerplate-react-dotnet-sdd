import { useEffect, useRef, useState, type ReactNode, type SubmitEvent } from 'react';
import type { ErroApi } from '../api/categoriasErro';
import { IndicadorCarregamento } from './IndicadorCarregamento';
import { MensagemErro } from './MensagemErro';

interface PropriedadesFormularioEntrada {
    /** Prefixo dos ids dos campos. */
    idBase: string;
    /** Envia as credenciais; nulo = concluído. */
    aoEnviar: (email: string, senha: string) => Promise<ErroApi | null>;
    /** Ações extras ao lado de "Entrar" (ex.: "Sair" no diálogo). */
    acoes?: ReactNode;
}

/**
 * Formulário de email e senha da tela de entrada e do diálogo de nova entrada (ui.md §2.2, §4,
 * §5): envio único com botão desabilitado e indicador anunciado; erros por categoria numa região
 * `role="alert"`; 429 desabilita o botão até o prazo de `Retry-After` e o libera sem reenviar.
 */
export function FormularioEntrada({ idBase, aoEnviar, acoes }: PropriedadesFormularioEntrada) {
    const [email, definirEmail] = useState('');
    const [senha, definirSenha] = useState('');
    const [pendente, definirPendente] = useState(false);
    const [bloqueado, definirBloqueado] = useState(false);
    const [erro, definirErro] = useState<ErroApi | null>(null);
    const enviando = useRef(false);
    const temporizadorBloqueio = useRef<ReturnType<typeof setTimeout> | undefined>(undefined);

    useEffect(
        () => () => {
            clearTimeout(temporizadorBloqueio.current);
        },
        [],
    );

    const enviar = async (evento: SubmitEvent<HTMLFormElement>): Promise<void> => {
        evento.preventDefault();
        if (enviando.current || bloqueado) {
            return;
        }
        enviando.current = true;
        definirPendente(true);
        definirErro(null);
        const resultado = await aoEnviar(email, senha);
        enviando.current = false;
        definirPendente(false);
        if (resultado === null) {
            return;
        }
        definirErro(resultado);
        definirSenha('');
        if (resultado.categoria === 'muitasTentativas') {
            definirBloqueado(true);
            const espera = (resultado.retryAfterSegundos ?? 60) * 1000;
            temporizadorBloqueio.current = setTimeout(() => {
                definirBloqueado(false);
            }, espera);
        }
    };

    return (
        <form className="flex flex-col gap-4" onSubmit={(evento) => void enviar(evento)}>
            <div className="flex flex-col gap-1">
                <label htmlFor={`${idBase}-email`} className="font-medium">
                    Email
                </label>
                <input
                    id={`${idBase}-email`}
                    name="email"
                    type="email"
                    autoComplete="username"
                    required
                    className="campo"
                    value={email}
                    onChange={(evento) => {
                        definirEmail(evento.target.value);
                    }}
                />
            </div>
            <div className="flex flex-col gap-1">
                <label htmlFor={`${idBase}-senha`} className="font-medium">
                    Senha
                </label>
                <input
                    id={`${idBase}-senha`}
                    name="senha"
                    type="password"
                    autoComplete="current-password"
                    required
                    className="campo"
                    value={senha}
                    onChange={(evento) => {
                        definirSenha(evento.target.value);
                    }}
                />
            </div>
            <div role="alert" className="text-red-800 empty:hidden">
                {erro !== null && <MensagemErro erro={erro} />}
            </div>
            {pendente && <IndicadorCarregamento rotulo="Entrando…" />}
            <div className="flex flex-wrap gap-3">
                <button type="submit" className="botao-primario" disabled={pendente || bloqueado}>
                    Entrar
                </button>
                {acoes}
            </div>
        </form>
    );
}
