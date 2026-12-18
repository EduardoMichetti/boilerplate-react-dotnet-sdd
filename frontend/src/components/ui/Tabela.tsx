import type { ReactNode } from 'react';

/** Coluna da `Tabela`: título do cabeçalho e conteúdo de cada linha. */
export interface ColunaTabela<T> {
    id: string;
    titulo: string;
    conteudo: (linha: T) => ReactNode;
    /** A célula desta coluna é o cabeçalho da linha (`<th scope="row">`). */
    cabecalhoLinha?: boolean;
}

interface PropriedadesTabela<T> {
    /** Legenda (`<caption>`): nome acessível da tabela. */
    legenda: string;
    /** Legenda só para leitores de tela, quando o título da tela já a mostra. */
    legendaOculta?: boolean;
    colunas: readonly ColunaTabela<T>[];
    linhas: readonly T[];
    chaveLinha: (linha: T) => string;
}

/** Tabela semântica (D68): `<caption>`, `<th scope="col">` e cabeçalho de linha. */
export function Tabela<T>({
    legenda,
    legendaOculta = false,
    colunas,
    linhas,
    chaveLinha,
}: PropriedadesTabela<T>) {
    return (
        <table className="w-full border-collapse text-left">
            <caption className={legendaOculta ? 'sr-only' : 'mb-2 text-left font-semibold'}>
                {legenda}
            </caption>
            <thead>
                <tr className="border-b border-borda">
                    {colunas.map((coluna) => (
                        <th key={coluna.id} scope="col" className="px-3 py-2 font-semibold">
                            {coluna.titulo}
                        </th>
                    ))}
                </tr>
            </thead>
            <tbody>
                {linhas.map((linha) => (
                    <tr key={chaveLinha(linha)} className="border-b border-borda">
                        {colunas.map((coluna) =>
                            coluna.cabecalhoLinha === true ? (
                                <th key={coluna.id} scope="row" className="px-3 py-2 font-medium">
                                    {coluna.conteudo(linha)}
                                </th>
                            ) : (
                                <td key={coluna.id} className="px-3 py-2">
                                    {coluna.conteudo(linha)}
                                </td>
                            ),
                        )}
                    </tr>
                ))}
            </tbody>
        </table>
    );
}
