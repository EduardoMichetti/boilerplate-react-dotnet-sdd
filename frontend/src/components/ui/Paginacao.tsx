import { Botao } from './Botao';

interface PropriedadesPaginacao {
    /** Página atual, a partir de 1. */
    pagina: number;
    totalPaginas: number;
    aoMudar: (pagina: number) => void;
}

/** Paginação anterior/próxima (D68), desabilitada nas pontas, com "Página N de M". */
export function Paginacao({ pagina, totalPaginas, aoMudar }: PropriedadesPaginacao) {
    return (
        <nav aria-label="Paginação" className="flex flex-wrap items-center gap-3">
            <Botao
                variante="secundaria"
                disabled={pagina <= 1}
                onClick={() => {
                    aoMudar(pagina - 1);
                }}
            >
                Anterior
            </Botao>
            <p>{`Página ${String(pagina)} de ${String(totalPaginas)}`}</p>
            <Botao
                variante="secundaria"
                disabled={pagina >= totalPaginas}
                onClick={() => {
                    aoMudar(pagina + 1);
                }}
            >
                Próxima
            </Botao>
        </nav>
    );
}
