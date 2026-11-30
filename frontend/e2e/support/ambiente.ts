import { existsSync, readFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

/**
 * Ambiente sintético do E2E (T210/T211): lido de `infra/.env.e2e.playwright.local`, gerado por
 * `infra/scripts/preparar-acesso-local.ps1`, com variáveis do processo prevalecendo. Só origem,
 * tenant e credenciais sintéticas.
 */
export const RAIZ_REPOSITORIO = join(dirname(fileURLToPath(import.meta.url)), '..', '..', '..');
export const ROTEIRO = join(RAIZ_REPOSITORIO, 'infra', 'scripts', 'preparar-acesso-local.ps1');
const ARQUIVO_AMBIENTE = join(RAIZ_REPOSITORIO, 'infra', '.env.e2e.playwright.local');

function lerArquivoAmbiente(): Record<string, string> {
    if (!existsSync(ARQUIVO_AMBIENTE)) {
        return {};
    }
    const valores: Record<string, string> = {};
    for (const linha of readFileSync(ARQUIVO_AMBIENTE, 'utf8').split(/\r?\n/)) {
        if (linha.startsWith('#') || !linha.includes('=')) {
            continue;
        }
        const posicao = linha.indexOf('=');
        valores[linha.slice(0, posicao).trim()] = linha.slice(posicao + 1);
    }
    return valores;
}

const doArquivo = lerArquivoAmbiente();

function valor(chave: string): string {
    const encontrado = process.env[chave] ?? doArquivo[chave];
    if (encontrado === undefined || encontrado === '') {
        throw new Error(
            `Variável ${chave} ausente: rode "pwsh ./infra/scripts/preparar-acesso-local.ps1" antes do E2E.`,
        );
    }
    return encontrado;
}

export interface ContaSintetica {
    email: string;
    senha: string;
    nome: string;
}

export interface AmbienteE2e {
    origem: string;
    idTenant: string;
    nomeEmpresa: string;
    contas: { a: ContaSintetica; b: ContaSintetica; sem: ContaSintetica };
}

let ambiente: AmbienteE2e | undefined;

/** Lido sob demanda: o `playwright.config.ts` pode carregar sem a stack preparada (ex.: `--list`). */
export function obterAmbiente(): AmbienteE2e {
    ambiente ??= {
        origem: valor('E2E_ORIGEM'),
        idTenant: valor('E2E_ID_TENANT'),
        nomeEmpresa: valor('E2E_NOME_EMPRESA'),
        contas: {
            a: { email: valor('E2E_EMAIL_A'), senha: valor('E2E_SENHA_A'), nome: 'Pessoa A' },
            b: { email: valor('E2E_EMAIL_B'), senha: valor('E2E_SENHA_B'), nome: 'Pessoa B' },
            sem: {
                email: valor('E2E_EMAIL_SEM'),
                senha: valor('E2E_SENHA_SEM'),
                nome: 'Pessoa Sem Permissão',
            },
        },
    };
    return ambiente;
}

/** Origem sem exigir o restante (para o `baseURL` da configuração). */
export function origemConfigurada(): string | undefined {
    return process.env.E2E_ORIGEM ?? doArquivo.E2E_ORIGEM;
}
