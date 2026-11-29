import type { ProblemDetails } from './tipos';

/** Categorias de erro de ui.md §3. */
export type CategoriaErro =
    | 'credenciaisInvalidas'
    | 'muitasTentativas'
    | 'conflitoSessao'
    | 'indisponibilidade'
    | 'erroInesperado'
    | 'sessaoEncerrada'
    | 'empresaIndisponivel'
    | 'semPermissao';

/** Erro de uma chamada à API, já classificado na categoria de ui.md §3. */
export class ErroApi extends Error {
    readonly categoria: CategoriaErro;
    readonly status: number | undefined;
    readonly codigo: string | undefined;
    readonly traceId: string | undefined;
    readonly retryAfterSegundos: number | undefined;

    constructor(dados: {
        categoria: CategoriaErro;
        status?: number | undefined;
        codigo?: string | undefined;
        traceId?: string | undefined;
        retryAfterSegundos?: number | undefined;
    }) {
        super(`Erro de API: ${dados.categoria}`);
        this.name = 'ErroApi';
        this.categoria = dados.categoria;
        this.status = dados.status;
        this.codigo = dados.codigo;
        this.traceId = dados.traceId;
        this.retryAfterSegundos = dados.retryAfterSegundos;
    }
}

/**
 * Classifica uma resposta de erro (ui.md §3). `problema` é nulo quando o corpo não é Problem
 * Details. 403 é `semPermissao` (a tela de contexto o trata; fora dela é erro inesperado).
 */
export function categorizar(status: number, problema: ProblemDetails | null): CategoriaErro {
    const codigo = problema?.code;
    if (status === 401) {
        return codigo === 'AUTH_INVALID' ? 'credenciaisInvalidas' : 'sessaoEncerrada';
    }
    if (status === 409) {
        if (codigo === 'TENANT_UNAVAILABLE') {
            return 'empresaIndisponivel';
        }
        return codigo === 'SESSION_CONFLICT' ? 'conflitoSessao' : 'erroInesperado';
    }
    if (status === 429) {
        return 'muitasTentativas';
    }
    if (status === 403) {
        return 'semPermissao';
    }
    if (status === 503) {
        return 'indisponibilidade';
    }
    return 'erroInesperado';
}

/** Mensagem pt-BR da categoria (ui.md §3). */
export function mensagemErro(erro: ErroApi): string {
    switch (erro.categoria) {
        case 'credenciaisInvalidas':
            return 'Email ou senha inválidos.';
        case 'muitasTentativas': {
            const minutos = Math.max(1, Math.ceil((erro.retryAfterSegundos ?? 60) / 60));
            return `Muitas tentativas. Tente novamente em cerca de ${String(minutos)} minuto(s).`;
        }
        case 'conflitoSessao':
            return 'Não foi possível concluir a entrada. Tente novamente.';
        case 'indisponibilidade':
            return 'Serviço indisponível no momento. Tente novamente.';
        case 'sessaoEncerrada':
            return 'Sua sessão foi encerrada.';
        case 'empresaIndisponivel':
            return 'Empresa indisponível no momento.';
        case 'semPermissao':
        case 'erroInesperado':
            return 'Ocorreu um erro inesperado.';
    }
}

/** Indica se a categoria mostra a referência copiável (`traceId`). */
export function mostraReferencia(erro: ErroApi): boolean {
    return erro.categoria === 'indisponibilidade' || erro.categoria === 'erroInesperado';
}
