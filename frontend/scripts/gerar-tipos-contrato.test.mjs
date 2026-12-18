// @vitest-environment node
// T275 (D52, G51): gerador de tipos do contrato sobre documentos OpenAPI sintéticos em memória.
import { mkdtempSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { afterEach, describe, expect, it } from 'vitest';
import { executar, gerarTipos } from './gerar-tipos-contrato.mjs';

/**
 * Documento OpenAPI mínimo com os esquemas dados.
 * @param {Record<string, unknown>} esquemas
 */
function documento(esquemas, versao = '9.8.7') {
    return {
        openapi: '3.0.3',
        info: { title: 'Teste', version: versao },
        paths: {},
        components: { schemas: esquemas },
    };
}

/** @type {string[]} */
const pastasTemporarias = [];

afterEach(() => {
    for (const pasta of pastasTemporarias.splice(0)) {
        rmSync(pasta, { recursive: true, force: true });
    }
});

/** Pasta temporária apagada depois do teste. */
function pastaTemporaria() {
    const pasta = mkdtempSync(join(tmpdir(), 'tipos-contrato-'));
    pastasTemporarias.push(pasta);
    return pasta;
}

describe('gerar-tipos-contrato (T275, D52)', () => {
    it('cabeçalho com a versão do contrato e o aviso de arquivo gerado', () => {
        // Arrange
        const entrada = documento({ Nome: { type: 'string' } }, '2.3.0');

        // Act
        const saida = gerarTipos(entrada);

        // Assert
        expect(saida.startsWith('/**\n')).toBe(true);
        expect(saida).toContain('contrato 2.3.0');
        expect(saida).toContain('Arquivo gerado: não editar.');
    });

    it('um export por esquema, na ordem do documento, com JSDoc da description', () => {
        // Arrange
        const entrada = documento({
            Primeiro: { type: 'string', description: 'Texto do primeiro.' },
            Segundo: { type: 'integer' },
        });

        // Act
        const saida = gerarTipos(entrada);

        // Assert
        expect(saida).toContain('/** Texto do primeiro. */\nexport type Primeiro = string;\n');
        expect(saida).toContain('export type Segundo = number;\n');
        expect(saida.indexOf('Primeiro')).toBeLessThan(saida.indexOf('Segundo'));
    });

    it('object: required obrigatório, demais opcionais, additionalProperties false fechado', () => {
        // Arrange
        const entrada = documento({
            Conta: {
                type: 'object',
                additionalProperties: false,
                required: ['id', 'ativo'],
                properties: {
                    id: { type: 'string' },
                    ativo: { type: 'boolean' },
                    nota: { type: 'number', description: 'Nota opcional.' },
                },
            },
        });

        // Act
        const saida = gerarTipos(entrada);

        // Assert
        expect(saida).toContain(
            [
                'export interface Conta {',
                '    id: string;',
                '    ativo: boolean;',
                '    /** Nota opcional. */',
                '    nota?: number;',
                '}',
            ].join('\n'),
        );
    });

    it('mapa tipado (additionalProperties com esquema) vira Record', () => {
        // Arrange
        const entrada = documento({
            Erros: {
                type: 'object',
                additionalProperties: { type: 'array', items: { type: 'string' } },
            },
        });

        // Act
        const saida = gerarTipos(entrada);

        // Assert
        expect(saida).toContain('export type Erros = Record<string, string[]>;');
    });

    it('array, enum de strings, $ref e allOf com um único $ref', () => {
        // Arrange
        const entrada = documento({
            Situacao: { type: 'string', enum: ['ativa', 'bloqueada'] },
            Lista: {
                type: 'object',
                additionalProperties: false,
                required: ['itens', 'situacao', 'motivo'],
                properties: {
                    itens: { type: 'array', items: { $ref: '#/components/schemas/Situacao' } },
                    situacao: { $ref: '#/components/schemas/Situacao' },
                    motivo: {
                        allOf: [{ $ref: '#/components/schemas/Situacao' }],
                        description: 'Motivo com descrição própria.',
                    },
                },
            },
        });

        // Act
        const saida = gerarTipos(entrada);

        // Assert
        expect(saida).toContain("export type Situacao = 'ativa' | 'bloqueada';");
        expect(saida).toContain('    itens: Situacao[];');
        expect(saida).toContain('    situacao: Situacao;');
        expect(saida).toContain('    /** Motivo com descrição própria. */\n    motivo: Situacao;');
    });

    it('nullable soma null; união em array ganha parênteses', () => {
        // Arrange
        const entrada = documento({
            Opcional: { type: 'string', nullable: true },
            Varios: {
                type: 'array',
                items: { type: 'string', enum: ['a', 'b'] },
            },
        });

        // Act
        const saida = gerarTipos(entrada);

        // Assert
        expect(saida).toContain('export type Opcional = string | null;');
        expect(saida).toContain("export type Varios = ('a' | 'b')[];");
    });

    it('writeOnly como campo comum, format só como JSDoc, not e validações ignorados', () => {
        // Arrange
        const entrada = documento({
            NaoVazio: {
                type: 'string',
                format: 'uuid',
                not: { enum: ['00000000-0000-0000-0000-000000000000'] },
            },
            Entrada: {
                type: 'object',
                additionalProperties: false,
                required: ['senha', 'quando'],
                minProperties: 1,
                properties: {
                    senha: { type: 'string', writeOnly: true, minLength: 1, maxLength: 128 },
                    quando: { type: 'string', format: 'date-time', description: 'Instante UTC.' },
                    tags: {
                        type: 'array',
                        uniqueItems: true,
                        items: { type: 'string', pattern: '^x' },
                    },
                    nota: { type: 'integer', minimum: 1, maximum: 5 },
                },
            },
        });

        // Act
        const saida = gerarTipos(entrada);

        // Assert
        expect(saida).toContain('/** Formato: `uuid`. */\nexport type NaoVazio = string;');
        expect(saida).toContain('    senha: string;');
        expect(saida).toContain(
            '    /**\n     * Instante UTC.\n     *\n     * Formato: `date-time`.\n     */\n    quando: string;',
        );
        expect(saida).toContain('    tags?: string[];');
        expect(saida).toContain('    nota?: number;');
    });

    it('objeto inline em array fica como literal de tipo', () => {
        // Arrange
        const entrada = documento({
            Modulo: {
                type: 'object',
                additionalProperties: false,
                required: ['contratos'],
                properties: {
                    contratos: {
                        type: 'array',
                        items: {
                            type: 'object',
                            additionalProperties: false,
                            required: ['id'],
                            properties: { id: { type: 'string' }, versao: { type: 'integer' } },
                        },
                    },
                },
            },
        });

        // Act
        const saida = gerarTipos(entrada);

        // Assert
        expect(saida).toContain(
            '    contratos: {\n        id: string;\n        versao?: number;\n    }[];',
        );
    });

    it.each([
        [
            'palavra-chave desconhecida',
            { type: 'string', example: 'x' },
            '#/components/schemas/Ruim',
        ],
        [
            'palavra-chave desconhecida aninhada',
            {
                type: 'object',
                additionalProperties: false,
                properties: { campo: { oneOf: [{ type: 'string' }] } },
            },
            '#/components/schemas/Ruim/properties/campo',
        ],
        [
            'allOf com mais de um item',
            { allOf: [{ type: 'string' }, { type: 'string' }] },
            '#/components/schemas/Ruim',
        ],
        ['$ref fora de components.schemas', { $ref: 'outro.json#/X' }, '#/components/schemas/Ruim'],
        [
            'enum que não é de strings',
            { type: 'integer', enum: [1, 2] },
            '#/components/schemas/Ruim',
        ],
    ])('falha com o caminho do esquema: %s', (_caso, esquema, caminho) => {
        // Arrange
        const entrada = documento({ Ruim: esquema });

        // Act
        const gerar = () => gerarTipos(entrada);

        // Assert
        expect(gerar).toThrow(caminho);
    });

    it('saída determinística: duas execuções, bytes iguais, LF e newline final', () => {
        // Arrange
        const entrada = documento({
            A: { type: 'string' },
            B: {
                type: 'object',
                additionalProperties: false,
                required: ['a'],
                properties: { a: { $ref: '#/components/schemas/A' } },
            },
        });

        // Act
        const primeira = gerarTipos(entrada);
        const segunda = gerarTipos(structuredClone(entrada));

        // Assert
        expect(segunda).toBe(primeira);
        expect(primeira.includes('\r')).toBe(false);
        expect(primeira.endsWith('}\n')).toBe(true);
    });

    it('modo gerar grava o arquivo; modo verificar passa quando igual e falha quando difere', () => {
        // Arrange
        const pasta = pastaTemporaria();
        const caminhoContrato = join(pasta, 'openapi.json');
        const caminhoSaida = join(pasta, 'contrato.gen.ts');
        writeFileSync(caminhoContrato, JSON.stringify(documento({ A: { type: 'string' } })));
        /** @type {string[]} */
        const mensagens = [];
        const registrar = (/** @type {string} */ mensagem) => mensagens.push(mensagem);

        // Act
        const codigoGerar = executar({ modo: 'gerar', caminhoContrato, caminhoSaida, registrar });
        const codigoIgual = executar({
            modo: 'verificar',
            caminhoContrato,
            caminhoSaida,
            registrar,
        });
        writeFileSync(
            caminhoContrato,
            JSON.stringify(documento({ A: { type: 'string' }, B: { type: 'boolean' } })),
        );
        const codigoDiferente = executar({
            modo: 'verificar',
            caminhoContrato,
            caminhoSaida,
            registrar,
        });

        // Assert
        expect(codigoGerar).toBe(0);
        expect(readFileSync(caminhoSaida, 'utf8')).toBe(
            gerarTipos(documento({ A: { type: 'string' } })),
        );
        expect(codigoIgual).toBe(0);
        expect(codigoDiferente).toBe(1);
        expect(mensagens.at(-1)).toContain('npm run tipos:gerar');
    });

    it('modo verificar falha quando o arquivo versionado não existe', () => {
        // Arrange
        const pasta = pastaTemporaria();
        const caminhoContrato = join(pasta, 'openapi.json');
        writeFileSync(caminhoContrato, JSON.stringify(documento({ A: { type: 'string' } })));
        /** @type {string[]} */
        const mensagens = [];

        // Act
        const codigo = executar({
            modo: 'verificar',
            caminhoContrato,
            caminhoSaida: join(pasta, 'ausente.ts'),
            registrar: (mensagem) => mensagens.push(mensagem),
        });

        // Assert
        expect(codigo).toBe(1);
        expect(mensagens.join('\n')).toContain('npm run tipos:gerar');
    });
});
