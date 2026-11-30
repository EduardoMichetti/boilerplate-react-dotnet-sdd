import { spawnSync } from 'node:child_process';
import { existsSync, mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, join } from 'node:path';
import AxeBuilder from '@axe-core/playwright';
import { test as base, expect, type Locator, type Page } from '@playwright/test';
import { obterAmbiente, RAIZ_REPOSITORIO, ROTEIRO, type ContaSintetica } from './ambiente';

export { expect };
export type { ContaSintetica };

// --- Roteiro da stack (T210) ---------------------------------------------------------------------

/** Código NTSTATUS de falha do processo (ex.: 0xC0000005), não um erro do roteiro. */
const ehQuebraDoProcesso = (status: number | null): boolean =>
    status === null || status >= 0xc0000000;

function executarRoteiro(argumentos: string[], tentativa = 1): void {
    const resultado = spawnSync(
        'pwsh',
        ['-NoLogo', '-NoProfile', '-NonInteractive', '-File', ROTEIRO, ...argumentos],
        { cwd: RAIZ_REPOSITORIO, stdio: ['ignore', 'pipe', 'pipe'], encoding: 'utf8' },
    );
    if (resultado.error !== undefined) {
        throw resultado.error;
    }
    if (resultado.status === 0) {
        return;
    }
    // As operações do roteiro são idempotentes: só a quebra do próprio pwsh é repetida, uma vez.
    if (ehQuebraDoProcesso(resultado.status) && tentativa === 1) {
        console.warn(
            `pwsh terminou com ${String(resultado.status)} em ${argumentos.join(' ')}; repetindo uma vez.`,
        );
        executarRoteiro(argumentos, 2);
        return;
    }
    throw new Error(
        `Roteiro ${argumentos.join(' ')} terminou com ${String(resultado.status)}.\n` +
            `${resultado.stdout}\n${resultado.stderr}`,
    );
}

/** Revoga as sessões da conta pelo host operacional (`-RevogarSessoes`). */
export function revogarSessoes(conta: ContaSintetica): void {
    executarRoteiro(['-RevogarSessoes', conta.email]);
}

/** Reinicia a API com a instalação inativa (`-ReiniciarInativa`): empresa indisponível. */
export function reiniciarInativa(): void {
    executarRoteiro(['-ReiniciarInativa']);
}

/** Reinicia a API com a instalação ativa (`-ReiniciarAtiva`) e espera a readiness. */
export function reiniciarAtiva(): void {
    executarRoteiro(['-ReiniciarAtiva']);
}

// --- Janela local de logins ------------------------------------------------------------------------

/**
 * Infraestrutura de teste, não regra da interface: o limite real de login é 5 por minuto por IP
 * (janela fixa) e todo o E2E sai do mesmo IP. Antes de cada `POST /sessions` a jornada espera até
 * haver no máximo 4 logins nos últimos 61 s (janela deslizante cobre qualquer janela fixa).
 * Persistido no diretório temporário do sistema (não em `test-results/`, limpo a cada execução),
 * para valer entre execuções seguidas e reinícios do worker; registros com mais de 61 s não contam.
 */
const ARQUIVO_JANELA = join(tmpdir(), 'bps-e2e-janela-login.json');
const LIMITE_LOGINS = 5;
const JANELA_MS = 61_000;

function lerJanela(): number[] {
    if (!existsSync(ARQUIVO_JANELA)) {
        return [];
    }
    const conteudo: unknown = JSON.parse(readFileSync(ARQUIVO_JANELA, 'utf8'));
    return Array.isArray(conteudo) ? conteudo.filter((item) => typeof item === 'number') : [];
}

export async function aguardarJanelaLogin(): Promise<void> {
    let instantes = lerJanela().filter((instante) => instante > Date.now() - JANELA_MS);
    if (instantes.length >= LIMITE_LOGINS) {
        const maisAntigo = instantes[instantes.length - LIMITE_LOGINS] ?? Date.now();
        const espera = maisAntigo + JANELA_MS - Date.now();
        if (espera > 0) {
            await new Promise((resolver) => setTimeout(resolver, espera));
        }
        instantes = instantes.filter((instante) => instante > Date.now() - JANELA_MS);
    }
    instantes.push(Date.now());
    mkdirSync(dirname(ARQUIVO_JANELA), { recursive: true });
    writeFileSync(ARQUIVO_JANELA, JSON.stringify(instantes));
}

/**
 * Espera até nenhum login nos últimos 61 s: a janela fixa do servidor (60 s) com certeza
 * recomeçou. Usado pelo teste do limite, que precisa partir de uma janela vazia.
 */
export async function aguardarJanelaVazia(): Promise<void> {
    const ultimo = Math.max(0, ...lerJanela());
    const espera = ultimo + JANELA_MS - Date.now();
    if (espera > 0) {
        await new Promise((resolver) => setTimeout(resolver, espera));
    }
}

/** Registra um login feito sem `entrar()` (o teste do limite), sem esperar. */
export function registrarLoginSemEspera(): void {
    const instantes = lerJanela();
    instantes.push(Date.now());
    mkdirSync(dirname(ARQUIVO_JANELA), { recursive: true });
    writeFileSync(ARQUIVO_JANELA, JSON.stringify(instantes));
}

/**
 * Preenche email e senha no formulário (tela de entrada ou diálogo) e clica "Entrar", respeitando
 * a janela local de logins. Não espera o resultado.
 */
export async function entrar(alvo: Page | Locator, conta: ContaSintetica): Promise<void> {
    await alvo.getByLabel('Email').fill(conta.email);
    await alvo.getByLabel('Senha').fill(conta.senha);
    await aguardarJanelaLogin();
    await alvo.getByRole('button', { name: 'Entrar', exact: true }).click();
}

/** Abre `/entrar`, entra com a conta e espera a tela de contexto. */
export async function entrarAteContexto(pagina: Page, conta: ContaSintetica): Promise<void> {
    await pagina.goto('/entrar');
    await expect(pagina.getByRole('heading', { name: 'Entrar', level: 1 })).toBeVisible();
    await entrar(pagina, conta);
    await expect(pagina).toHaveURL(/\/contexto$/);
    await expect(pagina.getByRole('heading', { name: 'Meu acesso', level: 1 })).toBeVisible();
}

/**
 * Retorno de foco à aba (ui.md §6). No Playwright toda página se considera focada, então o evento
 * `focus` da janela é disparado no navegador para acionar a revalidação.
 */
export async function ganharFoco(pagina: Page): Promise<void> {
    await pagina.evaluate(() => {
        window.dispatchEvent(new Event('focus'));
    });
}

// --- Acessibilidade ---------------------------------------------------------------------------------

/** axe sem violações `serious`/`critical` (WCAG 2.1 A/AA) no estado atual da página. */
export async function verificarAxe(pagina: Page, estado: string): Promise<void> {
    const resultado = await new AxeBuilder({ page: pagina })
        .withTags(['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa'])
        .analyze();
    const graves = resultado.violations
        .filter((violacao) => violacao.impact === 'serious' || violacao.impact === 'critical')
        .map((violacao) => ({
            regra: violacao.id,
            impacto: violacao.impact,
            alvos: violacao.nodes.map((no) => no.target.join(' ')),
        }));
    expect(graves, `axe em "${estado}"`).toEqual([]);
}

// --- Registro de rede e guardas de cada jornada ------------------------------------------------------

export interface RequisicaoRegistrada {
    pagina: Page;
    metodo: string;
    url: string;
    caminho: string;
    documento: boolean;
}

export class RegistroRede {
    readonly requisicoes: RequisicaoRegistrada[] = [];

    /** Marca a posição atual para filtrar só o que vier depois. */
    marcar(): number {
        return this.requisicoes.length;
    }

    desde(marca: number, pagina?: Page): RequisicaoRegistrada[] {
        return this.requisicoes
            .slice(marca)
            .filter((requisicao) => pagina === undefined || requisicao.pagina === pagina);
    }

    /** Chamadas à API (`/api/`) a partir da marca, como "MÉTODO /caminho". */
    chamadasApi(marca: number, pagina?: Page): string[] {
        return this.desde(marca, pagina)
            .filter((requisicao) => requisicao.caminho.startsWith('/api/'))
            .map((requisicao) => `${requisicao.metodo} ${requisicao.caminho}`);
    }
}

interface Fixtures {
    rede: RegistroRede;
    guardas: undefined;
}

export const test = base.extend<Fixtures>({
    rede: async ({ context }, usar) => {
        const registro = new RegistroRede();
        const observar = (pagina: Page): void => {
            pagina.on('request', (requisicao) => {
                const url = new URL(requisicao.url());
                registro.requisicoes.push({
                    pagina,
                    metodo: requisicao.method(),
                    url: requisicao.url(),
                    caminho: url.pathname,
                    documento:
                        requisicao.isNavigationRequest() &&
                        requisicao.resourceType() === 'document',
                });
            });
        };
        context.pages().forEach(observar);
        context.on('page', observar);
        await usar(registro);
    },

    // Guardas automáticas de toda jornada (NFR-006, NFR-012, D26, ui.md §8).
    guardas: [
        async ({ context, rede }, usar) => {
            const mensagensCsp: string[] = [];
            const observar = (pagina: Page): void => {
                pagina.on('console', (mensagem) => {
                    if (/content.security.policy/i.test(mensagem.text())) {
                        mensagensCsp.push(mensagem.text());
                    }
                });
            };
            context.pages().forEach(observar);
            context.on('page', observar);

            await usar(undefined);

            const { origem } = obterAmbiente();
            expect(mensagensCsp, 'nenhuma mensagem de CSP no console').toEqual([]);

            const foraDaOrigem = rede.requisicoes
                .map((requisicao) => requisicao.url)
                .filter((url) => !/^(data|blob|about):/.test(url))
                .filter((url) => new URL(url).origin !== origem);
            expect(foraDaOrigem, 'todas as requisições vão à mesma origem (NFR-006)').toEqual([]);

            for (const pagina of context.pages()) {
                if (pagina.isClosed() || !pagina.url().startsWith(origem)) {
                    continue;
                }
                const armazenamento = await pagina.evaluate(async () => ({
                    localStorage: window.localStorage.length,
                    sessionStorage: window.sessionStorage.length,
                    indexedDB: (await window.indexedDB.databases()).length,
                    serviceWorkers: (await navigator.serviceWorker.getRegistrations()).length,
                }));
                expect(armazenamento, 'armazenamento do navegador vazio (NFR-012)').toEqual({
                    localStorage: 0,
                    sessionStorage: 0,
                    indexedDB: 0,
                    serviceWorkers: 0,
                });
            }
        },
        { auto: true },
    ],
});

/** Contas e dados sintéticos do ambiente. */
export function ambiente() {
    return obterAmbiente();
}
