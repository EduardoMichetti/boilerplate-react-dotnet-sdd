// D52 (ADR 0006 §2, Revisão L5): gera `src/api/contrato.gen.ts` a partir do contrato HTTP
// versionado (`specs/001-fullstack-foundation/contracts/openapi.json`). Só módulos nativos do
// Node. Subconjunto suportado: object (required, additionalProperties false ou mapa tipado),
// array, string, integer, number, boolean, enum de strings, $ref, allOf com um único $ref,
// nullable, writeOnly (campo comum) e format (só JSDoc); `not` e palavras-chave só de validação
// são ignorados. Qualquer outra palavra-chave falha com o caminho do esquema.
//
// Uso: `node scripts/gerar-tipos-contrato.mjs` grava; `--verificar` gera em memória e falha se
// o arquivo versionado for diferente.
import { existsSync, readFileSync, writeFileSync } from 'node:fs';
import { resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const RAIZ_FRONTEND = fileURLToPath(new URL('..', import.meta.url));
const CONTRATO_PADRAO = resolve(
    RAIZ_FRONTEND,
    '../specs/001-fullstack-foundation/contracts/openapi.json',
);
const SAIDA_PADRAO = resolve(RAIZ_FRONTEND, 'src/api/contrato.gen.ts');
const PREFIXO_REFERENCIA = '#/components/schemas/';
const INDENTACAO = '    ';

/** Palavras-chave que mudam o tipo gerado ou viram JSDoc. */
const PALAVRAS_TIPO = new Set([
    'type',
    'properties',
    'required',
    'additionalProperties',
    'items',
    'enum',
    '$ref',
    'allOf',
    'nullable',
    'writeOnly',
    'format',
    'description',
    'not',
]);

/** Restrições de valor: validadas pelo servidor, sem efeito no tipo TypeScript. */
const PALAVRAS_VALIDACAO = new Set([
    'minLength',
    'maxLength',
    'pattern',
    'minimum',
    'maximum',
    'exclusiveMinimum',
    'exclusiveMaximum',
    'multipleOf',
    'minItems',
    'maxItems',
    'uniqueItems',
    'minProperties',
    'maxProperties',
]);

const IDENTIFICADOR = /^[A-Za-z_$][\w$]*$/;

/**
 * @typedef {Record<string, unknown>} Esquema
 */

/** @param {string} caminho @param {string} motivo */
function falhar(caminho, motivo) {
    return new Error(`gerar-tipos-contrato: ${motivo} em ${caminho}`);
}

/** @param {unknown} valor @returns {valor is Esquema} */
function ehObjeto(valor) {
    return typeof valor === 'object' && valor !== null && !Array.isArray(valor);
}

/** @param {Esquema} esquema @param {string} caminho */
function conferirPalavras(esquema, caminho) {
    for (const palavra of Object.keys(esquema)) {
        if (!PALAVRAS_TIPO.has(palavra) && !PALAVRAS_VALIDACAO.has(palavra)) {
            throw falhar(caminho, `palavra-chave não suportada "${palavra}"`);
        }
    }
}

/** @param {string} texto */
function escaparComentario(texto) {
    return texto.replaceAll('*/', '*\\/');
}

/**
 * Linhas do JSDoc de um esquema: `description` e, quando houver, `format`.
 * @param {Esquema} esquema
 * @returns {string[]}
 */
function linhasDocumentacao(esquema) {
    /** @type {string[]} */
    const linhas = [];
    if (typeof esquema.description === 'string') {
        linhas.push(...escaparComentario(esquema.description).split('\n'));
    }
    if (typeof esquema.format === 'string') {
        if (linhas.length > 0) {
            linhas.push('');
        }
        linhas.push(`Formato: \`${escaparComentario(esquema.format)}\`.`);
    }
    return linhas;
}

/** @param {string[]} linhas @param {string} recuo */
function comentario(linhas, recuo) {
    if (linhas.length === 0) {
        return '';
    }
    if (linhas.length === 1) {
        return `${recuo}/** ${linhas[0] ?? ''} */\n`;
    }
    const corpo = linhas.map((linha) => (linha === '' ? `${recuo} *` : `${recuo} * ${linha}`));
    return `${recuo}/**\n${corpo.join('\n')}\n${recuo} */\n`;
}

/** @param {string} referencia @param {string} caminho */
function nomeReferencia(referencia, caminho) {
    if (!referencia.startsWith(PREFIXO_REFERENCIA)) {
        throw falhar(caminho, `$ref fora de components.schemas "${referencia}"`);
    }
    return referencia.slice(PREFIXO_REFERENCIA.length);
}

/** @param {string} nome */
function nomePropriedade(nome) {
    return IDENTIFICADOR.test(nome) ? nome : `'${nome.replaceAll("'", "\\'")}'`;
}

/**
 * Tipo TypeScript de um esquema (sem `| null`).
 * @param {Esquema} esquema
 * @param {string} caminho
 * @param {number} nivel nível de indentação das propriedades de objeto inline
 * @returns {string}
 */
function tipoBase(esquema, caminho, nivel) {
    if (typeof esquema.$ref === 'string') {
        return nomeReferencia(esquema.$ref, caminho);
    }
    if (esquema.allOf !== undefined) {
        const partes = esquema.allOf;
        if (!Array.isArray(partes) || partes.length !== 1 || !ehObjeto(partes[0])) {
            throw falhar(caminho, 'allOf só é suportado com um único $ref');
        }
        const unico = partes[0];
        if (typeof unico.$ref !== 'string' || Object.keys(unico).length !== 1) {
            throw falhar(`${caminho}/allOf/0`, 'allOf só é suportado com um único $ref');
        }
        return nomeReferencia(unico.$ref, `${caminho}/allOf/0`);
    }
    if (esquema.enum !== undefined) {
        const valores = esquema.enum;
        if (
            !Array.isArray(valores) ||
            valores.length === 0 ||
            !valores.every((valor) => typeof valor === 'string') ||
            (esquema.type !== undefined && esquema.type !== 'string')
        ) {
            throw falhar(caminho, 'enum só é suportado com strings');
        }
        return valores.map((valor) => `'${valor.replaceAll("'", "\\'")}'`).join(' | ');
    }
    switch (esquema.type) {
        case 'string':
            return 'string';
        case 'integer':
        case 'number':
            return 'number';
        case 'boolean':
            return 'boolean';
        case 'array':
            return tipoArray(esquema, caminho, nivel);
        case 'object':
            return tipoObjetoInline(esquema, caminho, nivel);
        default:
            throw falhar(caminho, `type não suportado "${String(esquema.type)}"`);
    }
}

/** @param {Esquema} esquema @param {string} caminho @param {number} nivel */
function tipoArray(esquema, caminho, nivel) {
    const itens = esquema.items;
    if (!ehObjeto(itens)) {
        throw falhar(caminho, 'array sem items');
    }
    const tipoItem = tipo(itens, `${caminho}/items`, nivel);
    return tipoItem.includes(' | ') && !tipoItem.startsWith('{')
        ? `(${tipoItem})[]`
        : `${tipoItem}[]`;
}

/**
 * Tipo de um esquema, com `| null` quando `nullable`.
 * @param {Esquema} esquema @param {string} caminho @param {number} nivel
 */
function tipo(esquema, caminho, nivel) {
    conferirPalavras(esquema, caminho);
    const base = tipoBase(esquema, caminho, nivel);
    return esquema.nullable === true ? `${base} | null` : base;
}

/**
 * Propriedades de um objeto, uma por linha, com JSDoc e `?` fora de `required`.
 * @param {Esquema} esquema @param {string} caminho @param {number} nivel
 */
function corpoObjeto(esquema, caminho, nivel) {
    const propriedades = ehObjeto(esquema.properties) ? esquema.properties : {};
    const obrigatorias = new Set(Array.isArray(esquema.required) ? esquema.required : []);
    const recuo = INDENTACAO.repeat(nivel + 1);
    return Object.entries(propriedades)
        .map(([nome, propriedade]) => {
            const caminhoPropriedade = `${caminho}/properties/${nome}`;
            if (!ehObjeto(propriedade)) {
                throw falhar(caminhoPropriedade, 'propriedade sem esquema');
            }
            const opcional = obrigatorias.has(nome) ? '' : '?';
            const tipoPropriedade = tipo(propriedade, caminhoPropriedade, nivel + 1);
            return `${comentario(linhasDocumentacao(propriedade), recuo)}${recuo}${nomePropriedade(nome)}${opcional}: ${tipoPropriedade};`;
        })
        .join('\n');
}

/**
 * Forma do objeto: `fechado` (propriedades), `mapa` (additionalProperties com esquema).
 * @param {Esquema} esquema @param {string} caminho
 * @returns {'fechado' | 'mapa'}
 */
function formaObjeto(esquema, caminho) {
    const adicionais = esquema.additionalProperties;
    const temPropriedades = ehObjeto(esquema.properties);
    if (ehObjeto(adicionais)) {
        if (temPropriedades) {
            throw falhar(caminho, 'object com properties e mapa tipado não é suportado');
        }
        return 'mapa';
    }
    if (adicionais !== undefined && adicionais !== false) {
        throw falhar(caminho, 'additionalProperties só é suportado como false ou esquema');
    }
    return 'fechado';
}

/** @param {Esquema} esquema @param {string} caminho @param {number} nivel */
function tipoMapa(esquema, caminho, nivel) {
    const adicionais = /** @type {Esquema} */ (esquema.additionalProperties);
    return `Record<string, ${tipo(adicionais, `${caminho}/additionalProperties`, nivel)}>`;
}

/** @param {Esquema} esquema @param {string} caminho @param {number} nivel */
function tipoObjetoInline(esquema, caminho, nivel) {
    if (formaObjeto(esquema, caminho) === 'mapa') {
        return tipoMapa(esquema, caminho, nivel);
    }
    const corpo = corpoObjeto(esquema, caminho, nivel);
    if (corpo === '') {
        return 'Record<string, never>';
    }
    return `{\n${corpo}\n${INDENTACAO.repeat(nivel)}}`;
}

/**
 * Declaração de um esquema nomeado: `interface` para objeto fechado (regra
 * `consistent-type-definitions`), `type` para o resto.
 * @param {string} nome @param {Esquema} esquema
 */
function declaracao(nome, esquema) {
    const caminho = `${PREFIXO_REFERENCIA}${nome}`;
    conferirPalavras(esquema, caminho);
    const documentacao = comentario(linhasDocumentacao(esquema), '');
    const objetoFechado =
        esquema.type === 'object' &&
        esquema.nullable !== true &&
        formaObjeto(esquema, caminho) === 'fechado' &&
        ehObjeto(esquema.properties) &&
        Object.keys(esquema.properties).length > 0;
    if (objetoFechado) {
        return `${documentacao}export interface ${nome} {\n${corpoObjeto(esquema, caminho, 0)}\n}\n`;
    }
    return `${documentacao}export type ${nome} = ${tipo(esquema, caminho, 0)};\n`;
}

/**
 * Conteúdo de `contrato.gen.ts` para um documento OpenAPI: determinístico, LF, newline final.
 * @param {unknown} documento
 * @returns {string}
 */
export function gerarTipos(documento) {
    if (!ehObjeto(documento) || !ehObjeto(documento.info) || !ehObjeto(documento.components)) {
        throw falhar('#', 'documento OpenAPI sem info ou components');
    }
    const esquemas = documento.components.schemas;
    if (!ehObjeto(esquemas)) {
        throw falhar('#/components', 'documento sem components.schemas');
    }
    const versao = String(documento.info.version);
    const cabecalho = [
        '/**',
        ` * Tipos do contrato HTTP — contrato ${versao} (\`info.version\` de`,
        ' * `specs/001-fullstack-foundation/contracts/openapi.json`).',
        ' *',
        ' * Arquivo gerado: não editar. Regenere com `npm run tipos:gerar`',
        ' * (`scripts/gerar-tipos-contrato.mjs`, D52). Só `src/api/tipos.ts` importa este arquivo.',
        ' */',
        '',
    ].join('\n');
    const declaracoes = Object.entries(esquemas).map(([nome, esquema]) => {
        if (!ehObjeto(esquema)) {
            throw falhar(`${PREFIXO_REFERENCIA}${nome}`, 'esquema inválido');
        }
        return declaracao(nome, esquema);
    });
    return `${cabecalho}\n${declaracoes.join('\n')}`;
}

/**
 * Gera ou verifica o arquivo. Devolve o código de saída do processo.
 * @param {{
 *   modo: 'gerar' | 'verificar',
 *   caminhoContrato?: string,
 *   caminhoSaida?: string,
 *   registrar?: (mensagem: string) => void,
 * }} opcoes
 * @returns {number}
 */
export function executar({
    modo,
    caminhoContrato = CONTRATO_PADRAO,
    caminhoSaida = SAIDA_PADRAO,
    registrar = console.log,
}) {
    /** @type {unknown} */
    const documento = JSON.parse(readFileSync(caminhoContrato, 'utf8'));
    const gerado = gerarTipos(documento);
    if (modo === 'gerar') {
        writeFileSync(caminhoSaida, gerado, 'utf8');
        registrar(`Tipos do contrato gravados em ${caminhoSaida}.`);
        return 0;
    }
    const versionado = existsSync(caminhoSaida) ? readFileSync(caminhoSaida, 'utf8') : null;
    if (versionado === gerado) {
        registrar('Tipos do contrato em dia com o openapi.json.');
        return 0;
    }
    registrar(
        versionado === null
            ? `${caminhoSaida} não existe. Rode \`npm run tipos:gerar\`.`
            : `${caminhoSaida} difere do openapi.json. Rode \`npm run tipos:gerar\` e versione o resultado.`,
    );
    return 1;
}

if (process.argv[1] !== undefined && resolve(process.argv[1]) === fileURLToPath(import.meta.url)) {
    process.exitCode = executar({
        modo: process.argv.includes('--verificar') ? 'verificar' : 'gerar',
    });
}
