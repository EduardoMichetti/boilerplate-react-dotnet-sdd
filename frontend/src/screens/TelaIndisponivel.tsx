import { ReferenciaCopiavel } from '../components/ReferenciaCopiavel';
import { TituloTela } from '../components/TituloTela';

interface PropriedadesTelaIndisponivel {
    traceId?: string | undefined;
    /** Falha ao carregar arquivo da interface numa navegação que já era recarga: "Recarregar". */
    recarregar: boolean;
    aoTentarNovamente: () => void;
    aoRecarregar: () => void;
}

/**
 * Serviço indisponível (ui.md §2.2), fora da casca: referência copiável quando a API a devolveu e
 * ação manual — "Tentar novamente" refaz a carga uma vez por clique, sem repetição automática.
 */
export function TelaIndisponivel({
    traceId,
    recarregar,
    aoTentarNovamente,
    aoRecarregar,
}: PropriedadesTelaIndisponivel) {
    return (
        <section className="mx-auto flex w-full max-w-md flex-col gap-4">
            <TituloTela>Serviço indisponível</TituloTela>
            <p>Não foi possível carregar a aplicação agora.</p>
            {traceId !== undefined && <ReferenciaCopiavel traceId={traceId} />}
            <div>
                {recarregar ? (
                    <button type="button" className="botao-primario" onClick={aoRecarregar}>
                        Recarregar
                    </button>
                ) : (
                    <button type="button" className="botao-primario" onClick={aoTentarNovamente}>
                        Tentar novamente
                    </button>
                )}
            </div>
        </section>
    );
}
