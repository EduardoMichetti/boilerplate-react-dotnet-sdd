import { categorizar, ErroApi } from './categoriasErro';
import { ErroGravacaoNaoEnviada } from './ErroGravacaoNaoEnviada';
import type {
    AntiforgeryToken,
    CurrentUser,
    LoginResponse,
    ProblemDetails,
    PublicTenant,
    TenantContext,
} from './tipos';

/**
 * Modo da aba visto pelo transporte: só em `autenticado`/`reautenticando` o 401 `AUTH_REQUIRED`
 * abre a nova entrada (D35); em `semSessao` ele só rejeita a chamada.
 */
export type ModoSessao = 'semSessao' | 'autenticado' | 'reautenticando';

/** Avisos do transporte ao provedor de sessão (data-model §9). */
export interface OuvinteSessao {
    /** Primeiro 401 `AUTH_REQUIRED` de uma aba autenticada: uma única transição por episódio. */
    aoSessaoEncerrada: () => void;
    /** 409 `TENANT_UNAVAILABLE` numa aba com sessão. */
    aoEmpresaIndisponivel: () => void;
}

/** Opções de uma chamada. */
export interface OpcoesRequisicao {
    /** Corpo JSON. */
    corpo?: unknown;
    /** Cancelamento (TanStack Query). */
    sinal?: AbortSignal | undefined;
    /** Cabeçalhos extras (ex.: CSRF). */
    cabecalhos?: Record<string, string>;
    /**
     * Falso nas chamadas cujo 401/409 o próprio provedor trata (`/tenant`, `/me`, login, logout,
     * antiforgery): não entram na fila nem disparam transição.
     */
    tratarSessao?: boolean;
    /** Sem `X-Tenant-Id` (só `GET /api/v1/tenant`). */
    semTenant?: boolean;
}

/** Leitura pendente rejeitada porque o estado da aba foi descartado (outra conta, Sair). */
export class ErroLeituraDescartada extends Error {
    constructor() {
        super('Leitura descartada com o estado da aba.');
        this.name = 'ErroLeituraDescartada';
    }
}

interface LeituraPendente {
    executar: () => void;
    rejeitar: (motivo: unknown) => void;
}

const METODOS_SEGUROS = new Set(['GET', 'HEAD']);

/**
 * Transporte da interface sobre `fetch` (D25, D35, ADR 0006 §1): `same-origin`, `X-Tenant-Id`
 * em toda rota exceto `/api/v1/tenant`, Problem Details → categorias de ui.md §3, nenhuma
 * retentativa automática. Numa aba autenticada, leituras negadas por 401 ficam pendentes até a
 * nova entrada (repetidas uma vez pela mesma conta, rejeitadas no descarte) e gravações negadas
 * falham com {@link ErroGravacaoNaoEnviada}, nunca reenviadas. Não usa armazenamento do navegador.
 */
export class ClienteApi {
    readonly #fetch: typeof fetch;
    #idTenant: string | null = null;
    #ouvinte: OuvinteSessao | null = null;
    #modo: ModoSessao = 'semSessao';
    readonly #pendentes = new Set<LeituraPendente>();

    constructor(opcoes: { fetch?: typeof fetch } = {}) {
        this.#fetch = opcoes.fetch ?? ((entrada, init) => fetch(entrada, init));
    }

    /** Modo corrente. */
    get modo(): ModoSessao {
        return this.#modo;
    }

    /** Tenant da instalação (de `GET /api/v1/tenant`), enviado em `X-Tenant-Id`. */
    definirTenant(idTenant: string): void {
        this.#idTenant = idTenant;
    }

    /** Ouvinte do provedor de sessão. */
    definirOuvinte(ouvinte: OuvinteSessao | null): void {
        this.#ouvinte = ouvinte;
    }

    /** Modo da aba, comandado pelo provedor de sessão. */
    definirModo(modo: ModoSessao): void {
        this.#modo = modo;
    }

    /** Repete uma vez as leituras pendentes (restauração pela mesma conta). */
    repetirPendentes(): void {
        const leituras = [...this.#pendentes];
        this.#pendentes.clear();
        for (const leitura of leituras) {
            leitura.executar();
        }
    }

    /** Rejeita e esquece as leituras pendentes (descarte do estado da aba). */
    descartarPendentes(): void {
        const leituras = [...this.#pendentes];
        this.#pendentes.clear();
        for (const leitura of leituras) {
            leitura.rejeitar(new ErroLeituraDescartada());
        }
    }

    /** `GET /api/v1/tenant` (anônimo, sem `X-Tenant-Id`). */
    obterTenant(): Promise<PublicTenant> {
        return this.requisitar('GET', '/api/v1/tenant', { semTenant: true, tratarSessao: false });
    }

    /** `GET /api/v1/me` (401/409 tratados pelo provedor). */
    obterUsuarioAtual(): Promise<CurrentUser> {
        return this.requisitar('GET', '/api/v1/me', { tratarSessao: false });
    }

    /** `GET /api/v1/context` (pela TanStack Query; 401 → leitura pendente). */
    obterContexto(sinal?: AbortSignal): Promise<TenantContext> {
        return this.requisitar('GET', '/api/v1/context', { sinal });
    }

    /** Token antiforgery novo, obtido imediatamente antes do login/logout. */
    async #obterTokenCsrf(): Promise<Record<string, string>> {
        const token = await this.requisitar<AntiforgeryToken>('GET', '/api/v1/antiforgery-token', {
            tratarSessao: false,
        });
        return { [token.headerName]: token.requestToken };
    }

    /** Login: `GET antiforgery` → `POST /api/v1/sessions`. Nunca reenviado automaticamente. */
    async entrar(email: string, senha: string): Promise<LoginResponse> {
        const cabecalhos = await this.#obterTokenCsrf();
        return this.requisitar('POST', '/api/v1/sessions', {
            corpo: { email, password: senha },
            cabecalhos,
            tratarSessao: false,
        });
    }

    /** Logout: `GET antiforgery` → `DELETE /api/v1/sessions/current`. */
    async sair(): Promise<void> {
        const cabecalhos = await this.#obterTokenCsrf();
        await this.requisitar<undefined>('DELETE', '/api/v1/sessions/current', {
            cabecalhos,
            tratarSessao: false,
        });
    }

    /** Chamada genérica (rotas da fundação e de módulos). */
    requisitar<T>(metodo: string, caminho: string, opcoes: OpcoesRequisicao = {}): Promise<T> {
        return new Promise<T>((resolver, rejeitar) => {
            const tentar = (): void => {
                this.#executar<T>(metodo, caminho, opcoes).then(resolver, (erro: unknown) => {
                    this.#tratarFalha(erro, metodo, opcoes, tentar, rejeitar);
                });
            };
            tentar();
        });
    }

    #tratarFalha(
        erro: unknown,
        metodo: string,
        opcoes: OpcoesRequisicao,
        tentar: () => void,
        rejeitar: (motivo: unknown) => void,
    ): void {
        const comSessao = opcoes.tratarSessao !== false && this.#modo !== 'semSessao';
        if (!(erro instanceof ErroApi) || !comSessao) {
            rejeitar(erro);
            return;
        }

        if (erro.categoria === 'empresaIndisponivel') {
            this.#ouvinte?.aoEmpresaIndisponivel();
            rejeitar(erro);
            return;
        }

        if (erro.categoria !== 'sessaoEncerrada') {
            rejeitar(erro);
            return;
        }

        if (METODOS_SEGUROS.has(metodo.toUpperCase())) {
            this.#enfileirar(tentar, rejeitar, opcoes.sinal);
        } else {
            rejeitar(new ErroGravacaoNaoEnviada());
        }

        if (this.#modo === 'autenticado') {
            this.#modo = 'reautenticando';
            this.#ouvinte?.aoSessaoEncerrada();
        }
    }

    #enfileirar(
        tentar: () => void,
        rejeitar: (motivo: unknown) => void,
        sinal: AbortSignal | undefined,
    ): void {
        const leitura: LeituraPendente = { executar: tentar, rejeitar };
        this.#pendentes.add(leitura);
        sinal?.addEventListener(
            'abort',
            () => {
                if (this.#pendentes.delete(leitura)) {
                    rejeitar(sinal.reason);
                }
            },
            { once: true },
        );
    }

    async #executar<T>(metodo: string, caminho: string, opcoes: OpcoesRequisicao): Promise<T> {
        const cabecalhos = new Headers({ Accept: 'application/json', ...opcoes.cabecalhos });
        if (opcoes.semTenant !== true && this.#idTenant !== null) {
            cabecalhos.set('X-Tenant-Id', this.#idTenant);
        }
        const init: RequestInit = {
            method: metodo,
            headers: cabecalhos,
            credentials: 'same-origin',
        };
        if (opcoes.corpo !== undefined) {
            cabecalhos.set('Content-Type', 'application/json');
            init.body = JSON.stringify(opcoes.corpo);
        }
        if (opcoes.sinal !== undefined) {
            init.signal = opcoes.sinal;
        }

        let resposta: Response;
        try {
            resposta = await this.#fetch(caminho, init);
        } catch (erro) {
            if (opcoes.sinal?.aborted === true) {
                throw erro;
            }
            throw new ErroApi({ categoria: 'indisponibilidade' });
        }

        if (!resposta.ok) {
            const problema = await lerProblema(resposta);
            throw new ErroApi({
                categoria: categorizar(resposta.status, problema),
                status: resposta.status,
                codigo: problema?.code,
                traceId: problema?.traceId,
                retryAfterSegundos: lerRetryAfter(resposta),
            });
        }

        if (resposta.status === 204) {
            return undefined as T;
        }
        return (await resposta.json()) as T;
    }
}

async function lerProblema(resposta: Response): Promise<ProblemDetails | null> {
    if (!(resposta.headers.get('Content-Type') ?? '').includes('json')) {
        return null;
    }
    try {
        const corpo = (await resposta.json()) as Partial<ProblemDetails> | null;
        return corpo !== null && typeof corpo.code === 'string' ? (corpo as ProblemDetails) : null;
    } catch {
        return null;
    }
}

function lerRetryAfter(resposta: Response): number | undefined {
    const valor = resposta.headers.get('Retry-After');
    if (valor === null || !/^\d+$/.test(valor)) {
        return undefined;
    }
    return Number(valor);
}
