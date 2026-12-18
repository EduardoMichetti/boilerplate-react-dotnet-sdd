import { useEffect, useRef, useState, type ReactNode } from 'react';
import { Outlet, useLocation } from 'react-router';
import type { ErroApi } from '../../api/categoriasErro';
import { MensagemErro } from '../../components/MensagemErro';
import { Botao } from '../../components/ui/Botao';
import { useFaixaLargura } from '../../components/ui/useFaixaLargura';
import { useSessao } from '../../session/ProvedorSessao';
import { Cabecalho } from './Cabecalho';
import { NavegacaoPrincipal } from './NavegacaoPrincipal';
import { PularParaConteudo } from './PularParaConteudo';

const ID_NAVEGACAO = 'navegacao-principal';

/**
 * Casca autenticada (ADR 0007 §3, D39; ui.md §2.1–§2.2): "Pular para o conteúdo", cabeçalho com
 * empresa, usuário e "Sair", navegação principal e `<main>` com o `<Outlet>` da rota. Sem
 * navegação no estado "empresa indisponível". Falha ao sair mostra o aviso no topo do `<main>`
 * sem desmontar a tela atual. Ao trocar de rota, o foco vai ao título da tela.
 */
export function LayoutPrincipal({
    semNavegacao = false,
    children,
}: {
    semNavegacao?: boolean;
    children?: ReactNode;
}) {
    const sessao = useSessao();
    const { estado } = sessao;
    const faixa = useFaixaLargura();
    const { pathname } = useLocation();
    const [painelAberto, definirPainelAberto] = useState(false);
    const [trilhoExpandido, definirTrilhoExpandido] = useState(false);
    const [saindo, definirSaindo] = useState(false);
    const [erroSaida, definirErroSaida] = useState<ErroApi | null>(null);
    const botaoMenu = useRef<HTMLButtonElement>(null);

    const nomeEmpresa = 'tenant' in estado ? estado.tenant.displayName : '';
    const nomeUsuario = 'usuario' in estado ? estado.usuario.displayName : '';
    const comNavegacao = !semNavegacao;
    const estreita = faixa === 'estreita';

    // Foco no título ao trocar de tela (não na primeira renderização).
    const caminhoAnterior = useRef(pathname);
    useEffect(() => {
        if (caminhoAnterior.current === pathname) {
            return;
        }
        caminhoAnterior.current = pathname;
        document.querySelector<HTMLElement>('#conteudo [data-titulo-tela]')?.focus();
    }, [pathname]);

    // Esc fecha o painel (< md) e devolve o foco ao botão "Menu".
    useEffect(() => {
        if (!painelAberto || !estreita) {
            return;
        }
        const aoTeclar = (evento: KeyboardEvent): void => {
            if (evento.key === 'Escape') {
                definirPainelAberto(false);
                botaoMenu.current?.focus();
            }
        };
        document.addEventListener('keydown', aoTeclar);
        return () => {
            document.removeEventListener('keydown', aoTeclar);
        };
    }, [painelAberto, estreita]);

    const sair = async (): Promise<void> => {
        definirSaindo(true);
        definirErroSaida(null);
        const erro = await sessao.sair();
        definirSaindo(false);
        definirErroSaida(erro);
    };

    return (
        <div className="flex min-h-screen flex-col">
            <PularParaConteudo />
            <Cabecalho
                nomeEmpresa={nomeEmpresa}
                nomeUsuario={semNavegacao || estreita ? null : nomeUsuario}
                menu={
                    comNavegacao && estreita
                        ? {
                              aberto: painelAberto,
                              idPainel: ID_NAVEGACAO,
                              aoAlternar: () => {
                                  definirPainelAberto((aberto) => !aberto);
                              },
                          }
                        : null
                }
                refBotaoMenu={botaoMenu}
                saindo={saindo}
                aoSair={() => void sair()}
            />
            <div className="flex flex-1 flex-col md:flex-row">
                {comNavegacao && (
                    <NavegacaoPrincipal
                        id={ID_NAVEGACAO}
                        faixa={faixa}
                        trilhoExpandido={trilhoExpandido}
                        aoAlternarTrilho={() => {
                            definirTrilhoExpandido((expandido) => !expandido);
                        }}
                        painelAberto={painelAberto}
                        nomeUsuario={nomeUsuario}
                        aoEscolher={() => {
                            definirPainelAberto(false);
                        }}
                    />
                )}
                <main id="conteudo" tabIndex={-1} className="flex-1 p-4 focus:outline-none md:p-6">
                    {erroSaida !== null && (
                        <div
                            role="alert"
                            className="mb-4 rounded border border-perigo-borda bg-perigo-fundo p-3 text-perigo"
                        >
                            <MensagemErro erro={erroSaida} />
                            <Botao
                                variante="secundaria"
                                className="mt-2"
                                onClick={() => void sair()}
                            >
                                Tentar sair novamente
                            </Botao>
                        </div>
                    )}
                    {children ?? <Outlet />}
                </main>
            </div>
        </div>
    );
}
