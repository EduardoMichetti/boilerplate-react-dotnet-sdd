import { FormularioEntrada } from '../components/FormularioEntrada';
import { TituloTela } from '../components/TituloTela';
import type { AvisoEntrada } from '../session/estadosSessao';
import { useSessao } from '../session/ProvedorSessao';

const AVISOS: Record<AvisoEntrada, string> = {
    saidaOutraAba: 'Você saiu em outra aba.',
    sessaoEncerrada: 'Sua sessão foi encerrada.',
};

/** Tela de entrada (ui.md §2.2), fora da casca: nome da empresa, email, senha e Entrar. */
export function TelaEntrada() {
    const sessao = useSessao();
    const { estado } = sessao;
    const nomeEmpresa = 'tenant' in estado ? estado.tenant.displayName : '';
    const aviso = estado.tipo === 'anonimo' ? estado.aviso : undefined;

    return (
        <section className="mx-auto flex w-full max-w-sm flex-col gap-4">
            <TituloTela>Entrar</TituloTela>
            <p className="text-lg text-texto-suave">{nomeEmpresa}</p>
            {aviso !== undefined && (
                <p
                    role="status"
                    className="rounded border border-info-borda bg-info-fundo p-3 text-info"
                >
                    {AVISOS[aviso]}
                </p>
            )}
            <FormularioEntrada idBase="entrada" aoEnviar={sessao.entrar} />
        </section>
    );
}
