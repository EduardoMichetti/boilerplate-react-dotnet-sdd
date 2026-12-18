import { NavLink } from 'react-router';
import { IconeExpandir, IconeMeuAcesso, IconeRecolher } from '../../components/icons/Icones';
import { Botao } from '../../components/ui/Botao';
import type { FaixaLargura } from '../../components/ui/useFaixaLargura';

interface PropriedadesNavegacao {
    id: string;
    faixa: FaixaLargura;
    /** Trilho (`md`–`lg`) expandido com rótulos. */
    trilhoExpandido: boolean;
    aoAlternarTrilho: () => void;
    /** Painel (< `md`) aberto. */
    painelAberto: boolean;
    nomeUsuario: string;
    /** Item escolhido (fecha o painel < `md`). */
    aoEscolher: () => void;
}

/**
 * Navegação principal (ui.md §2.1, G38): um único item na L3, "Meu acesso", com
 * `aria-current="page"` pelo `NavLink`. ≥ `lg` coluna expandida; `md`–`lg` trilho com ícones e
 * "Expandir menu"/"Recolher menu"; < `md` painel abaixo do cabeçalho com o nome do usuário no
 * topo, aberto pelo botão "Menu". Estados só em memória; nenhum item de módulo.
 */
export function NavegacaoPrincipal(propriedades: PropriedadesNavegacao) {
    const { id, faixa, trilhoExpandido, aoAlternarTrilho, painelAberto, nomeUsuario, aoEscolher } =
        propriedades;
    const estreita = faixa === 'estreita';
    const comRotulo = faixa === 'larga' || estreita || trilhoExpandido;

    const largura = estreita
        ? 'w-full border-b'
        : comRotulo
          ? 'md:w-60 border-r'
          : 'md:w-16 border-r';

    return (
        <nav
            id={id}
            aria-label="Principal"
            hidden={estreita && !painelAberto}
            className={`${largura} border-borda bg-superficie-2 p-2`}
        >
            {estreita && <p className="px-3 py-2 font-medium text-texto-nav">{nomeUsuario}</p>}
            {faixa === 'media' && (
                <Botao
                    variante="icone"
                    className="mb-2"
                    aria-expanded={trilhoExpandido}
                    aria-controls={id}
                    onClick={aoAlternarTrilho}
                >
                    {trilhoExpandido ? <IconeRecolher /> : <IconeExpandir />}
                    <span className={trilhoExpandido ? '' : 'sr-only'}>
                        {trilhoExpandido ? 'Recolher menu' : 'Expandir menu'}
                    </span>
                </Botao>
            )}
            <ul className="flex flex-col gap-1">
                <li>
                    <NavLink
                        to="/contexto"
                        className="link-navegacao min-h-11"
                        onClick={aoEscolher}
                    >
                        <IconeMeuAcesso />
                        <span className={comRotulo ? '' : 'sr-only'}>Meu acesso</span>
                    </NavLink>
                </li>
            </ul>
        </nav>
    );
}
