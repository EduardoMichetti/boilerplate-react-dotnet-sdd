// Simulação de `fetch` por rota para os testes de componente (sem rede). Só os testes importam
// este arquivo; ele não entra no bundle.

/** Resposta simulada: pronta, erro de rede ou fábrica (permite respostas adiadas). */
export type RespostaSimulada = Response | Error | (() => Response | Promise<Response>);

/** Chamada registrada. */
export interface ChamadaSimulada {
    metodo: string;
    url: string;
    cabecalhos: Headers;
    corpo: string | undefined;
}

export const TRACE_ID = '0123456789abcdef0123456789abcdef';

/** Resposta JSON. */
export function json(
    status: number,
    corpo: unknown,
    cabecalhos: Record<string, string> = {},
): Response {
    return new Response(JSON.stringify(corpo), {
        status,
        headers: { 'Content-Type': 'application/json', ...cabecalhos },
    });
}

/** Resposta Problem Details com `code` e `traceId`. */
export function problema(
    status: number,
    codigo: string,
    cabecalhos: Record<string, string> = {},
): Response {
    return new Response(
        JSON.stringify({
            type: 'about:blank',
            title: 'Problema',
            status,
            code: codigo,
            traceId: TRACE_ID,
        }),
        { status, headers: { 'Content-Type': 'application/problem+json', ...cabecalhos } },
    );
}

/** 204 sem corpo. */
export function semConteudo(): Response {
    return new Response(null, { status: 204 });
}

/** Resposta que só chega quando o teste chamar `liberar`. */
export function adiada(): {
    resposta: () => Promise<Response>;
    liberar: (resposta: Response) => void;
} {
    let liberar: (resposta: Response) => void = () => undefined;
    const promessa = new Promise<Response>((resolver) => {
        liberar = resolver;
    });
    return {
        resposta: () => promessa,
        liberar: (resposta) => {
            liberar(resposta);
        },
    };
}

/**
 * `fetch` falso: respostas por rota (`'GET /api/v1/me'`), consumidas em ordem; quando a fila da
 * rota acaba, usa a resposta padrão da rota (`sempre`), se houver.
 */
export class FetchSimulado {
    readonly chamadas: ChamadaSimulada[] = [];
    readonly naoSimuladas: string[] = [];
    readonly #filas = new Map<string, RespostaSimulada[]>();
    readonly #padroes = new Map<string, () => Response>();

    /** Enfileira respostas de uma rota. */
    responder(rota: string, ...respostas: RespostaSimulada[]): this {
        this.#filas.set(rota, [...(this.#filas.get(rota) ?? []), ...respostas]);
        return this;
    }

    /** Resposta padrão de uma rota, usada quando a fila dela está vazia. */
    sempre(rota: string, fabrica: () => Response): this {
        this.#padroes.set(rota, fabrica);
        return this;
    }

    /** Chamadas de uma rota (`'GET /api/v1/me'`). */
    chamadasDe(rota: string): ChamadaSimulada[] {
        return this.chamadas.filter((c) => `${c.metodo} ${c.url}` === rota);
    }

    /** Rotas chamadas, na ordem. */
    rotas(): string[] {
        return this.chamadas.map((c) => `${c.metodo} ${c.url}`);
    }

    readonly fetch = (entrada: RequestInfo | URL, init?: RequestInit): Promise<Response> => {
        const url =
            typeof entrada === 'string'
                ? entrada
                : entrada instanceof URL
                  ? entrada.pathname
                  : entrada.url;
        const metodo = (init?.method ?? 'GET').toUpperCase();
        this.chamadas.push({
            metodo,
            url,
            cabecalhos: new Headers(init?.headers),
            corpo: typeof init?.body === 'string' ? init.body : undefined,
        });
        const rota = `${metodo} ${url}`;
        const proxima = this.#filas.get(rota)?.shift();
        if (proxima === undefined) {
            const padrao = this.#padroes.get(rota);
            if (padrao !== undefined) {
                return Promise.resolve(padrao());
            }
            this.naoSimuladas.push(rota);
            return Promise.reject(new TypeError(`Rota não simulada: ${rota}`));
        }
        if (proxima instanceof Error) {
            return Promise.reject(proxima);
        }
        return Promise.resolve(typeof proxima === 'function' ? proxima() : proxima);
    };
}
