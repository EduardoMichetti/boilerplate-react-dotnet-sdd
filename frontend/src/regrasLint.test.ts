// @vitest-environment node
// Regras de lint da L5 (D52, D53, D55, D56, D66, D67) com a configuração do projeto sobre trechos
// sintéticos: cada regra tem o caso recusado e o caso aceito (G52). Os trechos não existem em
// disco, então a análise tipada fica desligada (`disableTypeChecked`); as regras verificadas não
// dependem de tipos e vêm do `eslint.config.js` sem alteração.
import { ESLint } from 'eslint';
import { join } from 'node:path';
import { fileURLToPath } from 'node:url';
import tseslint from 'typescript-eslint';
import { describe, expect, it } from 'vitest';

const RAIZ_FRONTEND = fileURLToPath(new URL('..', import.meta.url));
const REGRAS_VERIFICADAS = new Set(['no-restricted-imports', 'no-restricted-syntax']);
const eslint = new ESLint({
    cwd: RAIZ_FRONTEND,
    overrideConfig: tseslint.configs.disableTypeChecked,
});

/** Mensagens das regras verificadas para o trecho no caminho dado (relativo à raiz do frontend). */
async function achados(codigo: string, caminho: string): Promise<string[]> {
    const [resultado] = await eslint.lintText(codigo, { filePath: join(RAIZ_FRONTEND, caminho) });
    if (resultado === undefined) {
        throw new Error(`Sem resultado de lint para ${caminho}.`);
    }
    const fatais = resultado.messages.filter((mensagem) => mensagem.fatal === true);
    if (fatais.length > 0) {
        throw new Error(`Erro de análise em ${caminho}: ${fatais[0]?.message ?? ''}`);
    }
    return resultado.messages
        .filter((mensagem) => mensagem.ruleId !== null && REGRAS_VERIFICADAS.has(mensagem.ruleId))
        .map((mensagem) => `${mensagem.ruleId ?? ''}: ${mensagem.message}`);
}

const TELA = 'src/screens/Exemplo.tsx';
const KIT = 'src/components/ui/Exemplo.tsx';

describe('regras de lint da L5', () => {
    it('Zod: import nomeado recusado', async () => {
        // Arrange
        const codigo = "import { z } from 'zod';\nexport const esquema = z.string();\n";

        // Act
        const mensagens = await achados(codigo, TELA);

        // Assert
        expect(mensagens).toEqual([expect.stringContaining('import * as z')]);
    });

    it('Zod: import * as z aceito', async () => {
        // Arrange
        const codigo = "import * as z from 'zod';\nexport const esquema = z.string();\n";

        // Act
        const mensagens = await achados(codigo, TELA);

        // Assert
        expect(mensagens).toEqual([]);
    });

    it.each(['@base-ui/react', '@base-ui/react/select', '@base-ui/react/scroll-area'])(
        'Base UI: %s recusado',
        async (origem) => {
            // Arrange
            const codigo = `import * as Base from '${origem}';\nexport const x = Base;\n`;

            // Act
            const mensagens = await achados(codigo, TELA);

            // Assert
            expect(mensagens).toEqual([expect.stringContaining('no-restricted-imports')]);
        },
    );

    it('Base UI: subpath permitido (menu) aceito', async () => {
        // Arrange
        const codigo = "import { Menu } from '@base-ui/react/menu';\nexport const x = Menu;\n";

        // Act
        const mensagens = await achados(codigo, TELA);

        // Assert
        expect(mensagens).toEqual([]);
    });

    it.each([
        ['../api/contrato.gen', TELA],
        ['./contrato.gen', 'src/api/ClienteApi.ts'],
        ['@/api/contrato.gen', TELA],
    ])('contrato.gen: %s em %s recusado', async (origem, caminho) => {
        // Arrange
        const codigo = `import type { CurrentUser } from '${origem}';\nexport type X = CurrentUser;\n`;

        // Act
        const mensagens = await achados(codigo, caminho);

        // Assert
        expect(mensagens).toEqual([expect.stringContaining('contrato.gen')]);
    });

    it('contrato.gen: em src/api/tipos.ts aceito', async () => {
        // Arrange
        const codigo = "export type { CurrentUser } from './contrato.gen';\n";

        // Act
        const mensagens = await achados(codigo, 'src/api/tipos.ts');

        // Assert
        expect(mensagens).toEqual([]);
    });

    it('chave de consulta literal fora de src/api/consultas*.ts recusada', async () => {
        // Arrange
        const codigo = [
            "import { useQuery } from '@tanstack/react-query';",
            'export function useExemplo() {',
            "    return useQuery({ queryKey: ['foundation', 'exemplo'], queryFn: () => 1 });",
            '}',
            '',
        ].join('\n');

        // Act
        const mensagens = await achados(codigo, TELA);

        // Assert
        expect(mensagens).toEqual([expect.stringContaining('consultas')]);
    });

    it('chave de consulta literal em src/api/consultas*.ts aceita', async () => {
        // Arrange
        const codigo = [
            "import { useQuery } from '@tanstack/react-query';",
            'export function useExemplo() {',
            "    return useQuery({ queryKey: ['foundation', 'exemplo'], queryFn: () => 1 });",
            '}',
            '',
        ].join('\n');

        // Act
        const mensagens = await achados(codigo, 'src/api/consultasExemplo.ts');

        // Assert
        expect(mensagens).toEqual([]);
    });

    it.each([
        ['src/screens/Exemplo.tsx', 'bg-slate-100'],
        ['src/components/Exemplo.tsx', 'text-blue-700'],
        ['src/components/ui/Exemplo.tsx', 'hover:border-red-300'],
        ['src/app/shell/Exemplo.tsx', 'aria-[current=page]:bg-blue-100'],
        ['src/screens/Exemplo.tsx', 'backdrop:bg-slate-900/70'],
        ['src/screens/Exemplo.tsx', 'bg-white'],
    ])('cor fixa em %s (%s) recusada', async (caminho, classe) => {
        // Arrange
        const codigo = `export const Exemplo = () => <div className="p-2 ${classe}" />;\n`;

        // Act
        const mensagens = await achados(codigo, caminho);

        // Assert
        expect(mensagens).toEqual([expect.stringContaining('token')]);
    });

    it('cor fixa em template literal recusada', async () => {
        // Arrange
        const codigo =
            'export const Exemplo = ({ a }: { a: string }) => <div className={`${a} text-amber-950`} />;\n';

        // Act
        const mensagens = await achados(codigo, TELA);

        // Assert
        expect(mensagens).toEqual([expect.stringContaining('token')]);
    });

    it('classes de token aceitas', async () => {
        // Arrange
        const codigo =
            'export const Exemplo = () => <div className="bg-superficie text-texto border-borda hover:bg-superficie-2" />;\n';

        // Act
        const mensagens = await achados(codigo, TELA);

        // Assert
        expect(mensagens).toEqual([]);
    });

    it.each([
        '@/api/ClienteApi',
        '@/session/ProvedorSessao',
        '@/app/Roteador',
        '@/screens/TelaContexto',
        '@modules/exemplo',
        '../MensagemErro',
        '../../api/ClienteApi',
    ])('base compartilhada: %s recusado em src/components/ui', async (origem) => {
        // Arrange
        const codigo = `import * as Fora from '${origem}';\nexport const x = Fora;\n`;

        // Act
        const mensagens = await achados(codigo, KIT);

        // Assert
        expect(mensagens).toEqual([expect.stringContaining('ADR 0009')]);
    });

    it('base compartilhada: react, a própria base e ícones aceitos em src/components/ui', async () => {
        // Arrange
        const codigo = [
            "import { useId } from 'react';",
            "import { IconeMenu } from '../icons/Icones';",
            "import { Botao } from './Botao';",
            'export const x = [useId, IconeMenu, Botao];',
            '',
        ].join('\n');

        // Act
        const mensagens = await achados(codigo, KIT);

        // Assert
        expect(mensagens).toEqual([]);
    });

    it.each(['@modules/exemplo', '@modules/exemplo/publico', '../modules/exemplo'])(
        'fundação: %s recusado fora de src/app/composicao.ts',
        async (origem) => {
            // Arrange
            const codigo = `import * as Modulo from '${origem}';\nexport const x = Modulo;\n`;

            // Act
            const mensagens = await achados(codigo, TELA);

            // Assert
            expect(mensagens).toEqual([expect.stringContaining('ADR 0009')]);
        },
    );

    it('fundação: @modules/* aceito em src/app/composicao.ts', async () => {
        // Arrange
        const codigo = "import * as Modulo from '@modules/exemplo';\nexport const x = Modulo;\n";

        // Act
        const mensagens = await achados(codigo, 'src/app/composicao.ts');

        // Assert
        expect(mensagens).toEqual([]);
    });
});
