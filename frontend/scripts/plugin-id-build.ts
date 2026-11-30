import { createHash } from 'node:crypto';
import { readdirSync, readFileSync } from 'node:fs';
import { join, relative, sep } from 'node:path';
import type { Plugin } from 'vite';

/** Nome do arquivo gravado em `dist/` e lido pela API na inicialização (D23, operations §8). */
export const ARQUIVO_ID_BUILD = '.vite/id-build.txt';

/** Entradas cujo conteúdo define o build da interface (D23). */
const ENTRADAS_FIXAS = ['index.html', 'package-lock.json', 'vite.config.ts'] as const;

/**
 * Calcula o `buildId`: 32 caracteres hexadecimais minúsculos iniciais do SHA-256 sobre o
 * caminho relativo e o conteúdo de `src/**`, `index.html`, `package-lock.json` e
 * `vite.config.ts`, em ordem estável. Quebras de linha CRLF são normalizadas para LF, para que
 * o mesmo commit gere o mesmo id no Windows e no Linux. Não contém versão, commit, data nem
 * ambiente.
 */
export function calcularIdBuild(raiz: string): string {
    const arquivosSrc = readdirSync(join(raiz, 'src'), { recursive: true, withFileTypes: true })
        .filter((entrada) => entrada.isFile())
        .map((entrada) => relative(raiz, join(entrada.parentPath, entrada.name)));

    const caminhos = [...ENTRADAS_FIXAS, ...arquivosSrc]
        .map((caminho) => caminho.split(sep).join('/'))
        .sort((a, b) => (a < b ? -1 : a > b ? 1 : 0));

    const hash = createHash('sha256');
    for (const caminho of caminhos) {
        const conteudo = readFileSync(join(raiz, caminho)).toString('utf8').replace(/\r\n/g, '\n');
        hash.update(caminho);
        hash.update('\0');
        hash.update(conteudo);
        hash.update('\0');
    }

    return hash.digest('hex').slice(0, 32);
}

/**
 * Plugin Vite local do `buildId` (D23): calcula o id antes do bundle, injeta-o como a constante
 * global `__ID_BUILD__` e, no build, grava-o em `dist/.vite/id-build.txt`.
 */
export function pluginIdBuild(): Plugin {
    let idBuild = '';

    return {
        name: 'bps-id-build',
        config(configuracao) {
            idBuild = calcularIdBuild(configuracao.root ?? process.cwd());
            return { define: { __ID_BUILD__: JSON.stringify(idBuild) } };
        },
        generateBundle() {
            this.emitFile({ type: 'asset', fileName: ARQUIVO_ID_BUILD, source: idBuild });
        },
    };
}
