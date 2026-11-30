import { mensagemErro, mostraReferencia, type ErroApi } from '../api/categoriasErro';
import { ReferenciaCopiavel } from './ReferenciaCopiavel';

/** Mensagem da categoria de ui.md §3 e, quando cabível, a referência copiável. */
export function MensagemErro({ erro }: { erro: ErroApi }) {
    return (
        <>
            <p>{mensagemErro(erro)}</p>
            {mostraReferencia(erro) && erro.traceId !== undefined && (
                <ReferenciaCopiavel traceId={erro.traceId} />
            )}
        </>
    );
}
