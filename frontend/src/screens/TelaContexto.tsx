import { ErroApi } from '../api/categoriasErro';
import { useContextoAcesso } from '../api/consultasFundacao';
import { IndicadorCarregamento } from '../components/IndicadorCarregamento';
import { ListaPermissoes } from '../components/ListaPermissoes';
import { MensagemErro } from '../components/MensagemErro';
import { TituloTela } from '../components/TituloTela';
import { Botao } from '../components/ui/Botao';
import { ValidadeSessao } from '../components/ValidadeSessao';
import { useSessao } from '../session/ProvedorSessao';
import { TelaSemPermissaoContexto } from './TelaSemPermissaoContexto';

/**
 * Contexto de acesso (ui.md §2.2), dentro da casca: conta, empresa corrente, validade da sessão
 * e permissões efetivas com descrição e código. O resultado da consulta `['foundation',
 * 'context']` distingue `autenticado` (200) de `semPermissaoContexto` (403). Sem botão Sair
 * próprio: ele fica no cabeçalho da casca.
 */
export function TelaContexto() {
    const { estado } = useSessao();
    const consulta = useContextoAcesso();

    if (
        consulta.isError &&
        consulta.error instanceof ErroApi &&
        consulta.error.categoria === 'semPermissao'
    ) {
        return <TelaSemPermissaoContexto />;
    }

    return (
        <section className="flex flex-col gap-6">
            <TituloTela>Meu acesso</TituloTela>
            {consulta.isPending && <IndicadorCarregamento />}
            {consulta.isError && (
                <div
                    role="alert"
                    className="rounded border border-perigo-borda bg-perigo-fundo p-3 text-perigo"
                >
                    <MensagemErro
                        erro={
                            consulta.error instanceof ErroApi
                                ? consulta.error
                                : new ErroApi({ categoria: 'erroInesperado' })
                        }
                    />
                    <Botao
                        variante="secundaria"
                        className="mt-2"
                        onClick={() => void consulta.refetch()}
                    >
                        Tentar novamente
                    </Botao>
                </div>
            )}
            {consulta.isSuccess && (
                <>
                    <dl className="grid gap-1">
                        <dt className="font-medium">Conta</dt>
                        <dd>
                            {consulta.data.user.displayName} ({consulta.data.user.email})
                        </dd>
                        <dt className="font-medium">Empresa</dt>
                        <dd>{consulta.data.tenant.displayName}</dd>
                    </dl>
                    {'usuario' in estado && (
                        <ValidadeSessao
                            expiraEm={estado.usuario.sessionExpiresAt}
                            inatividadeMinutos={estado.usuario.sessionIdleTimeoutMinutes}
                        />
                    )}
                    <section aria-labelledby="titulo-permissoes" className="flex flex-col gap-2">
                        <h2 id="titulo-permissoes" className="text-lg font-semibold">
                            Permissões
                        </h2>
                        <ListaPermissoes detalhes={consulta.data.permissionDetails} />
                    </section>
                </>
            )}
        </section>
    );
}
