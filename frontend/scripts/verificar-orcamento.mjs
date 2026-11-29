// T208 (NFR-013, D30): soma o tamanho gzip do JavaScript do carregamento inicial — o chunk de
// entrada e seus imports estáticos, a partir de `dist/.vite/manifest.json` — e falha acima do
// limite de `orcamento.json`. Chunks dinâmicos (`import()`) não contam. Manifesto ausente ou sem
// entrada encerra com falha (verificação inconclusiva nunca aprova). Sem dependências.
import { existsSync, readFileSync } from 'node:fs';
import { join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { gzipSync } from 'node:zlib';

const RAIZ = fileURLToPath(new URL('..', import.meta.url));
const DIST = join(RAIZ, 'dist');
const MANIFESTO = join(DIST, '.vite', 'manifest.json');

/** @param {string} mensagem */
function falhar(mensagem) {
    console.error(`Orçamento: ${mensagem}`);
    process.exit(1);
}

/**
 * @param {string} caminho
 * @returns {unknown}
 */
function lerJson(caminho) {
    return JSON.parse(readFileSync(caminho, 'utf8'));
}

const orcamento = /** @type {{ limiteBytesGzip: number }} */ (
    lerJson(join(RAIZ, 'orcamento.json'))
);
if (!Number.isInteger(orcamento.limiteBytesGzip) || orcamento.limiteBytesGzip <= 0) {
    falhar('limiteBytesGzip inválido em orcamento.json.');
}

if (!existsSync(MANIFESTO)) {
    falhar('dist/.vite/manifest.json ausente; rode `npm run build` antes.');
}

const manifesto =
    /** @type {Record<string, { file: string; isEntry?: boolean; imports?: string[] }>} */ (
        lerJson(MANIFESTO)
    );
const entradas = Object.keys(manifesto).filter((chave) => manifesto[chave]?.isEntry === true);
if (entradas.length === 0) {
    falhar('nenhuma entrada no manifesto; verificação inconclusiva.');
}

/** @type {Set<string>} */
const visitados = new Set();
/** @param {string} chave */
function visitar(chave) {
    if (visitados.has(chave)) {
        return;
    }
    const item = manifesto[chave];
    if (item === undefined) {
        falhar(`import estático "${chave}" ausente do manifesto.`);
    }
    visitados.add(chave);
    for (const importado of item.imports ?? []) {
        visitar(importado);
    }
}
for (const entrada of entradas) {
    visitar(entrada);
}

let total = 0;
for (const chave of [...visitados].sort()) {
    const arquivo = manifesto[chave].file;
    if (!arquivo.endsWith('.js')) {
        continue;
    }
    const bytes = gzipSync(readFileSync(join(DIST, arquivo)), { level: 9 }).length;
    total += bytes;
    console.log(`${arquivo}: ${String(bytes)} bytes gzip`);
}

if (total === 0) {
    falhar('nenhum JavaScript inicial encontrado; verificação inconclusiva.');
}

const limite = orcamento.limiteBytesGzip;
console.log(`Total inicial: ${String(total)} bytes gzip (limite ${String(limite)}).`);
if (total > limite) {
    falhar(
        `JavaScript inicial de ${String(total)} bytes gzip acima do limite de ${String(limite)}.`,
    );
}
