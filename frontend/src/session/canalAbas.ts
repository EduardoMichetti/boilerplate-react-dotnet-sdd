/** Nome do canal entre abas (D36). */
export const NOME_CANAL_SESSAO = 'bps-sessao';

/** Única mensagem trocada entre abas, sem dados. */
export interface MensagemLogout {
    tipo: 'logout';
}

/** Canal entre abas da mesma origem. */
export interface CanalAbas {
    /** Avisa as outras abas do logout explícito (204 ou 401 ao sair). */
    avisarLogout(): void;
    fechar(): void;
}

/**
 * Abre o `BroadcastChannel('bps-sessao')` (D36): só `{ tipo: 'logout' }`, enviada somente após
 * logout explícito. Expiração, revogação e "Sair" do diálogo não avisam. Sem armazenamento.
 */
export function abrirCanalAbas(aoReceberLogout: () => void): CanalAbas {
    if (typeof BroadcastChannel === 'undefined') {
        return { avisarLogout: () => undefined, fechar: () => undefined };
    }
    const canal = new BroadcastChannel(NOME_CANAL_SESSAO);
    canal.onmessage = (evento: MessageEvent<unknown>) => {
        const dados = evento.data;
        if (
            typeof dados === 'object' &&
            dados !== null &&
            (dados as Partial<MensagemLogout>).tipo === 'logout'
        ) {
            aoReceberLogout();
        }
    };
    return {
        avisarLogout: () => {
            const mensagem: MensagemLogout = { tipo: 'logout' };
            canal.postMessage(mensagem);
        },
        fechar: () => {
            canal.close();
        },
    };
}
