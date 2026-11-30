import { TituloTela } from '../components/TituloTela';
import { useSessao } from '../session/ProvedorSessao';

/** Sem permissão de contexto (ui.md §2.2): `/context` 403 com `/me` 200; só Sair (cabeçalho). */
export function TelaSemPermissaoContexto() {
    const { estado } = useSessao();
    if (!('usuario' in estado)) {
        return null;
    }
    return (
        <section className="flex flex-col gap-4">
            <TituloTela>Meu acesso</TituloTela>
            <dl className="grid gap-1">
                <dt className="font-medium">Conta</dt>
                <dd>
                    {estado.usuario.displayName} ({estado.usuario.email})
                </dd>
                <dt className="font-medium">Empresa</dt>
                <dd>{estado.tenant.displayName}</dd>
            </dl>
            <p
                role="status"
                className="rounded border border-amber-300 bg-amber-50 p-3 text-amber-950"
            >
                Sua conta não tem permissão para ver o contexto de acesso.
            </p>
        </section>
    );
}
