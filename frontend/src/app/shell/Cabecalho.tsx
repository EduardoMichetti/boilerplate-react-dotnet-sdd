import type { Ref } from 'react';
import { IndicadorCarregamento } from '../../components/IndicadorCarregamento';
import { IconeMenu } from '../../components/icons/Icones';
import { Botao } from '../../components/ui/Botao';

interface PropriedadesCabecalho {
    nomeEmpresa: string;
    /** Nome do usuário no cabeçalho (≥ `md`); abaixo de `md` vai ao topo do painel "Menu". */
    nomeUsuario: string | null;
    /** Botão "Menu" (< `md`); nulo quando não há navegação ou na faixa larga/média. */
    menu: { aberto: boolean; idPainel: string; aoAlternar: () => void } | null;
    /** Botão "Menu", que recebe o foco quando Esc fecha o painel. */
    refBotaoMenu: Ref<HTMLButtonElement>;
    saindo: boolean;
    aoSair: () => void;
}

/** Cabeçalho da casca (ui.md §2.1): empresa, usuário, botão "Menu" (< `md`) e "Sair". */
export function Cabecalho({
    nomeEmpresa,
    nomeUsuario,
    menu,
    refBotaoMenu,
    saindo,
    aoSair,
}: PropriedadesCabecalho) {
    return (
        <header className="flex items-center gap-3 border-b border-borda bg-superficie px-4 py-2">
            {menu !== null && (
                <Botao
                    ref={refBotaoMenu}
                    variante="icone"
                    className="min-h-11 min-w-11"
                    aria-expanded={menu.aberto}
                    aria-controls={menu.idPainel}
                    onClick={menu.aoAlternar}
                >
                    <IconeMenu />
                    <span>Menu</span>
                </Botao>
            )}
            <p className="min-w-0 flex-1 truncate font-semibold">{nomeEmpresa}</p>
            {nomeUsuario !== null && <p className="truncate text-texto-suave">{nomeUsuario}</p>}
            {saindo && <IndicadorCarregamento rotulo="Saindo…" />}
            <Botao variante="secundaria" className="min-h-11" disabled={saindo} onClick={aoSair}>
                Sair
            </Botao>
        </header>
    );
}
