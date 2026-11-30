import { useQueryClient } from '@tanstack/react-query';
import {
    createContext,
    use,
    useCallback,
    useEffect,
    useMemo,
    useRef,
    useState,
    type ReactNode,
} from 'react';
import { NavigationType, useLocation, useNavigate, useNavigationType } from 'react-router';
import { ErroApi } from '../api/categoriasErro';
import { revalidarConsultasAtivas } from '../api/clienteConsultas';
import { useClienteApi } from '../api/contextoClienteApi';
import type { CurrentUser, PublicTenant } from '../api/tipos';
import { haNovaVersao } from '../update/idBuild';
import { instalarRecargaUnica } from '../update/recargaUnica';
import { abrirCanalAbas, type CanalAbas } from './canalAbas';
import { temSessao, transicionar, type EstadoSessao, type EventoSessao } from './estadosSessao';
import { ouvirEventosRevalidacao, useExecucaoUnica } from './revalidacao';

/** Desfecho de uma revalidação de `/me` (D36, D38). */
export type ResultadoRevalidacao =
    | { tipo: 'ignorada' }
    | { tipo: 'mesmaConta' }
    | { tipo: 'outraConta' }
    | { tipo: 'semSessao' }
    | { tipo: 'empresaIndisponivel' }
    | { tipo: 'falha'; erro: ErroApi };

/** Valor exposto às telas. */
export interface ValorSessao {
    estado: EstadoSessao;
    /** Chave da árvore protegida: muda a cada descarte (remontagem). */
    geracao: number;
    novaVersao: boolean;
    /** Login pela tela de entrada; nulo = concluído. */
    entrar: (email: string, senha: string) => Promise<ErroApi | null>;
    /** Login pelo diálogo de nova entrada; nulo = concluído (restaurado, trocado ou empresa indisponível). */
    entrarNovamente: (email: string, senha: string) => Promise<ErroApi | null>;
    /** "Sair" do cabeçalho; devolve o erro quando a saída falhou (rede, 5xx). */
    sair: () => Promise<ErroApi | null>;
    /** "Sair" do diálogo: descarta sem chamar o servidor e sem avisar outras abas. */
    sairDoDialogo: () => void;
    /** "Tentar novamente" manual da indisponibilidade: refaz a carga uma vez. */
    tentarNovamente: () => void;
}

const ContextoSessao = createContext<ValorSessao | null>(null);

/** Estado e ações da sessão da aba. */
export function useSessao(): ValorSessao {
    const valor = use(ContextoSessao);
    if (valor === null) {
        throw new Error('ProvedorSessao ausente.');
    }
    return valor;
}

function comoErroApi(erro: unknown): ErroApi {
    return erro instanceof ErroApi ? erro : new ErroApi({ categoria: 'erroInesperado' });
}

/**
 * Provedor de sessão (data-model §9, D35, D36, D38): carga `tenant` → `me`, login, nova entrada
 * no próprio local com estado preservado, logout com aviso entre abas, revalidação por foco,
 * visibilidade e navegação (uma por vez, sem polling) e descarte com `queryClient.clear()`.
 * `/context` fica na TanStack Query. Sem temporizador e sem armazenamento do navegador.
 */
export function ProvedorSessao({ children }: { children: ReactNode }) {
    const cliente = useClienteApi();
    const clienteConsultas = useQueryClient();
    const navegar = useNavigate();
    const { pathname } = useLocation();
    const tipoNavegacao = useNavigationType();

    const [estado, definirEstado] = useState<EstadoSessao>({ tipo: 'carregando' });
    const [geracao, definirGeracao] = useState(0);
    const [novaVersao, definirNovaVersao] = useState(false);

    const estadoAtual = useRef<EstadoSessao>(estado);
    const focoAnterior = useRef<Element | null>(null);
    const focarAoRestaurar = useRef(false);
    const canal = useRef<CanalAbas | null>(null);
    /** Navegação feita pelo próprio provedor (após login, logout ou troca de conta): não revalida. */
    const navegacaoPropria = useRef(false);

    const aplicar = useCallback(
        (evento: EventoSessao): EstadoSessao => {
            const proximo = transicionar(estadoAtual.current, evento);
            estadoAtual.current = proximo;
            cliente.definirModo(
                proximo.tipo === 'reautenticando'
                    ? 'reautenticando'
                    : temSessao(proximo)
                      ? 'autenticado'
                      : 'semSessao',
            );
            definirEstado(proximo);
            return proximo;
        },
        [cliente],
    );

    const verificarVersao = useCallback((tenant: PublicTenant) => {
        if (haNovaVersao(tenant.buildId)) {
            definirNovaVersao(true);
        }
    }, []);

    /** Descarta usuário, permissões, fila, cache da Query e a árvore protegida. */
    const descartar = useCallback(() => {
        clienteConsultas.clear();
        cliente.descartarPendentes();
        definirGeracao((g) => g + 1);
    }, [cliente, clienteConsultas]);

    const entrarEmReautenticacao = useCallback(() => {
        if (estadoAtual.current.tipo !== 'autenticado') {
            return;
        }
        focoAnterior.current = document.activeElement;
        aplicar({ tipo: 'sessaoEncerrada' });
    }, [aplicar]);

    const restaurar = useCallback(
        (usuario: CurrentUser) => {
            focarAoRestaurar.current = true;
            aplicar({ tipo: 'sessaoRestaurada', usuario });
            cliente.repetirPendentes();
            void revalidarConsultasAtivas(clienteConsultas);
        },
        [aplicar, cliente, clienteConsultas],
    );

    const abrirSessao = useCallback(
        (tenant: PublicTenant, usuario: CurrentUser) => {
            aplicar({ tipo: 'sessaoAberta', tenant, usuario });
            navegacaoPropria.current = true;
            void navegar('/contexto');
        },
        [aplicar, navegar],
    );

    const irParaEntrada = useCallback(
        (tenant: PublicTenant, aviso?: 'saidaOutraAba' | 'sessaoEncerrada') => {
            descartar();
            aplicar({ tipo: 'semSessao', tenant, aviso });
            navegacaoPropria.current = true;
            void navegar('/entrar');
        },
        [aplicar, descartar, navegar],
    );

    const revalidarAgora = useCallback(async (): Promise<ResultadoRevalidacao> => {
        if (estadoAtual.current.tipo === 'carregando') {
            return { tipo: 'ignorada' };
        }
        try {
            const tenant = await cliente.obterTenant();
            verificarVersao(tenant);
            aplicar({ tipo: 'tenantAtualizado', tenant });
        } catch {
            // Revalidação não derruba a aba: a falha aparece na próxima chamada da tela.
        }

        const antes = estadoAtual.current;
        if (antes.tipo !== 'autenticado' && antes.tipo !== 'reautenticando') {
            return { tipo: 'ignorada' };
        }
        let usuario: CurrentUser;
        try {
            usuario = await cliente.obterUsuarioAtual();
        } catch (erro) {
            const erroApi = comoErroApi(erro);
            if (erroApi.categoria === 'sessaoEncerrada') {
                entrarEmReautenticacao();
                return { tipo: 'semSessao' };
            }
            if (erroApi.categoria === 'empresaIndisponivel') {
                aplicar({ tipo: 'empresaIndisponivel' });
                return { tipo: 'empresaIndisponivel' };
            }
            return { tipo: 'falha', erro: erroApi };
        }

        const atual = estadoAtual.current;
        if (atual.tipo !== 'autenticado' && atual.tipo !== 'reautenticando') {
            return { tipo: 'ignorada' };
        }
        if (usuario.id !== atual.usuario.id) {
            descartar();
            abrirSessao(atual.tenant, usuario);
            return { tipo: 'outraConta' };
        }
        if (atual.tipo === 'reautenticando') {
            restaurar(usuario);
        } else {
            aplicar({ tipo: 'usuarioRevalidado', usuario });
            void revalidarConsultasAtivas(clienteConsultas);
        }
        return { tipo: 'mesmaConta' };
    }, [
        abrirSessao,
        aplicar,
        cliente,
        clienteConsultas,
        descartar,
        entrarEmReautenticacao,
        restaurar,
        verificarVersao,
    ]);

    // Uma revalidação por vez (D36).
    const revalidar = useExecucaoUnica(revalidarAgora);

    const carregar = useCallback(async () => {
        aplicar({ tipo: 'carregar' });
        let tenant: PublicTenant;
        try {
            tenant = await cliente.obterTenant();
        } catch (erro) {
            aplicar({ tipo: 'falhaCarga', traceId: comoErroApi(erro).traceId });
            return;
        }
        cliente.definirTenant(tenant.id);
        verificarVersao(tenant);
        try {
            const usuario = await cliente.obterUsuarioAtual();
            aplicar({ tipo: 'sessaoAberta', tenant, usuario });
        } catch (erro) {
            const erroApi = comoErroApi(erro);
            if (erroApi.categoria === 'sessaoEncerrada') {
                aplicar({ tipo: 'semSessao', tenant });
            } else if (erroApi.categoria === 'empresaIndisponivel') {
                aplicar({ tipo: 'empresaIndisponivel', tenant });
            } else {
                aplicar({ tipo: 'falhaCarga', traceId: erroApi.traceId });
            }
        }
    }, [aplicar, cliente, verificarVersao]);

    /** Conclui um login aceito: `GET /me` e decide restaurar, trocar ou abrir a sessão. */
    const concluirEntrada = useCallback(async (): Promise<ErroApi | null> => {
        let usuario: CurrentUser;
        try {
            usuario = await cliente.obterUsuarioAtual();
        } catch (erro) {
            const erroApi = comoErroApi(erro);
            if (erroApi.categoria === 'empresaIndisponivel') {
                aplicar({ tipo: 'empresaIndisponivel' });
                return null;
            }
            return erroApi;
        }
        const atual = estadoAtual.current;
        if (atual.tipo === 'reautenticando' && atual.usuario.id === usuario.id) {
            restaurar(usuario);
            return null;
        }
        if (!('tenant' in atual)) {
            return new ErroApi({ categoria: 'erroInesperado' });
        }
        if (atual.tipo === 'reautenticando') {
            descartar();
        }
        abrirSessao(atual.tenant, usuario);
        return null;
    }, [abrirSessao, aplicar, cliente, descartar, restaurar]);

    const entrar = useCallback(
        async (email: string, senha: string): Promise<ErroApi | null> => {
            try {
                await cliente.entrar(email, senha);
            } catch (erro) {
                return comoErroApi(erro);
            }
            return concluirEntrada();
        },
        [cliente, concluirEntrada],
    );

    const entrarNovamente = useCallback(
        async (email: string, senha: string): Promise<ErroApi | null> => {
            try {
                await cliente.entrar(email, senha);
            } catch (erro) {
                const erroApi = comoErroApi(erro);
                if (erroApi.categoria !== 'conflitoSessao') {
                    return erroApi;
                }
                // D38: uma única revalidação de /me, sem novo antiforgery e sem reenviar o login.
                const resultado = await revalidar();
                if (resultado.tipo === 'semSessao') {
                    return erroApi;
                }
                return resultado.tipo === 'falha' ? resultado.erro : null;
            }
            return concluirEntrada();
        },
        [cliente, concluirEntrada, revalidar],
    );

    const sair = useCallback(async (): Promise<ErroApi | null> => {
        const atual = estadoAtual.current;
        if (!('tenant' in atual)) {
            return null;
        }
        try {
            await cliente.sair();
        } catch (erro) {
            const erroApi = comoErroApi(erro);
            if (erroApi.categoria !== 'sessaoEncerrada') {
                return erroApi;
            }
            irParaEntrada(atual.tenant, 'sessaoEncerrada');
            canal.current?.avisarLogout();
            return null;
        }
        irParaEntrada(atual.tenant);
        canal.current?.avisarLogout();
        return null;
    }, [cliente, irParaEntrada]);

    const sairDoDialogo = useCallback(() => {
        const atual = estadoAtual.current;
        if ('tenant' in atual) {
            irParaEntrada(atual.tenant);
        }
    }, [irParaEntrada]);

    const tentarNovamente = useCallback(() => {
        void carregar();
    }, [carregar]);

    // Carga inicial (uma vez por aba, também sob StrictMode).
    const cargaIniciada = useRef(false);
    useEffect(() => {
        if (!cargaIniciada.current) {
            cargaIniciada.current = true;
            void carregar();
        }
    }, [carregar]);

    // Avisos do transporte: 401 em aba autenticada e 409 TENANT_UNAVAILABLE.
    useEffect(() => {
        cliente.definirOuvinte({
            aoSessaoEncerrada: entrarEmReautenticacao,
            aoEmpresaIndisponivel: () => {
                aplicar({ tipo: 'empresaIndisponivel' });
            },
        });
        return () => {
            cliente.definirOuvinte(null);
        };
    }, [aplicar, cliente, entrarEmReautenticacao]);

    // Aviso de logout de outra aba.
    useEffect(() => {
        const aberto = abrirCanalAbas(() => {
            const atual = estadoAtual.current;
            if (temSessao(atual) && 'tenant' in atual) {
                irParaEntrada(atual.tenant, 'saidaOutraAba');
            }
        });
        canal.current = aberto;
        return () => {
            aberto.fechar();
            canal.current = null;
        };
    }, [irParaEntrada]);

    // Revalidação por foco e visibilidade.
    useEffect(
        () =>
            ouvirEventosRevalidacao(() => {
                void revalidar();
            }),
        [revalidar],
    );

    // Revalidação por navegação do usuário entre rotas (não na primeira renderização, nem em
    // redirecionamentos `replace` ou navegações feitas pelo próprio provedor).
    const ultimoCaminho = useRef(pathname);
    useEffect(() => {
        if (ultimoCaminho.current === pathname) {
            return;
        }
        ultimoCaminho.current = pathname;
        const propria = navegacaoPropria.current;
        navegacaoPropria.current = false;
        if (!propria && tipoNavegacao !== NavigationType.Replace) {
            void revalidar();
        }
    }, [pathname, tipoNavegacao, revalidar]);

    // Recarga única em vite:preloadError (D36).
    useEffect(
        () =>
            instalarRecargaUnica({
                suspensa: () => estadoAtual.current.tipo === 'reautenticando',
                aoSuspender: () => {
                    definirNovaVersao(true);
                },
                aoImpedir: () => {
                    aplicar({ tipo: 'falhaRecurso' });
                },
            }),
        [aplicar],
    );

    // Foco devolvido ao elemento que o tinha (ou ao título da tela) após a restauração.
    useEffect(() => {
        if (estado.tipo !== 'autenticado' || !focarAoRestaurar.current) {
            return;
        }
        focarAoRestaurar.current = false;
        const anterior = focoAnterior.current;
        focoAnterior.current = null;
        if (anterior instanceof HTMLElement && anterior.isConnected && anterior !== document.body) {
            anterior.focus();
        } else {
            document.querySelector<HTMLElement>('main [data-titulo-tela]')?.focus();
        }
    }, [estado]);

    const valor = useMemo<ValorSessao>(
        () => ({
            estado,
            geracao,
            novaVersao,
            entrar,
            entrarNovamente,
            sair,
            sairDoDialogo,
            tentarNovamente,
        }),
        [
            estado,
            geracao,
            novaVersao,
            entrar,
            entrarNovamente,
            sair,
            sairDoDialogo,
            tentarNovamente,
        ],
    );

    return <ContextoSessao value={valor}>{children}</ContextoSessao>;
}
