/**
 * Gravação (método não seguro) negada por 401 numa aba autenticada (D35, FR-004): nunca é
 * reenviada. A tela mostra a mensagem e o usuário decide repetir depois de entrar.
 */
export class ErroGravacaoNaoEnviada extends Error {
    constructor() {
        super('A ação não foi concluída. Repita após entrar.');
        this.name = 'ErroGravacaoNaoEnviada';
    }
}
