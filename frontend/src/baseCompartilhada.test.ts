// @vitest-environment node
// ADR 0009 §2 e §3 (D66, G52): a base compartilhada do frontend (`src/components/ui/` e
// `src/components/icons/`) importa só `react`, `react-dom`, `@base-ui/react/*` e a própria base.
// Cobre importação relativa, que a regra de lint por alias não pega. Os casos negativos são
// conteúdo sintético em memória, passado à mesma função que varre os arquivos reais.
import { readdirSync, readFileSync } from 'node:fs';
import { join, posix, relative, sep } from 'node:path';
import { fileURLToPath } from 'node:url';
import { describe, expect, it } from 'vitest';

const RAIZ_FRONTEND = fileURLToPath(new URL('..', import.meta.url));
const PASTAS_BASE = ['src/components/ui', 'src/components/icons'] as const;
const PACOTES_PERMITIDOS = /^(react|react-dom)(\/.*)?$|^@base-ui\/react\/[a-z-]+$/;
/** Fontes de produção da base; testes ficam de fora (importam vitest e o preparo dos testes). */
const EXTENSOES = /(?<!\.test)\.(ts|tsx)$/;

/** Origens de `import`, `export … from` e `import()` de um arquivo. */
function origensImportadas(conteudo: string): string[] {
    const padroes = [
        /\bimport\s+(?:type\s+)?(?:[\w*{}\s,]+?\s+from\s+)?['"]([^'"]+)['"]/g,
        /\bexport\s+(?:type\s+)?[\w*{}\s,]+?\s+from\s+['"]([^'"]+)['"]/g,
        /\bimport\(\s*['"]([^'"]+)['"]\s*\)/g,
    ];
    return padroes.flatMap((padrao) =>
        [...conteudo.matchAll(padrao)].flatMap((achado) =>
            achado[1] === undefined ? [] : [achado[1]],
        ),
    );
}

/** Verdadeiro quando o caminho (relativo à raiz do frontend, com `/`) está numa pasta da base. */
function dentroDaBase(caminho: string): boolean {
    return PASTAS_BASE.some((pasta) => caminho === pasta || caminho.startsWith(`${pasta}/`));
}

/**
 * Importações proibidas de um arquivo da base: pacote fora da lista, alias (`@/…`, `@modules/…`)
 * ou relativa que sai da base. `caminhoArquivo` é relativo à raiz do frontend, com `/`.
 */
function importacoesProibidas(caminhoArquivo: string, conteudo: string): string[] {
    return origensImportadas(conteudo).filter((origem) => {
        if (origem.startsWith('.')) {
            const destino = posix.normalize(posix.join(posix.dirname(caminhoArquivo), origem));
            return !dentroDaBase(destino);
        }
        return !PACOTES_PERMITIDOS.test(origem);
    });
}

/** Arquivos `.ts`/`.tsx` (sem testes) das pastas da base, com caminho relativo à raiz do frontend. */
function arquivosDaBase(): string[] {
    return PASTAS_BASE.flatMap((pasta) =>
        readdirSync(join(RAIZ_FRONTEND, pasta), { recursive: true, withFileTypes: true })
            .filter((entrada) => entrada.isFile() && EXTENSOES.test(entrada.name))
            .map((entrada) =>
                relative(RAIZ_FRONTEND, join(entrada.parentPath, entrada.name))
                    .split(sep)
                    .join('/'),
            ),
    );
}

describe('base compartilhada do frontend (ADR 0009)', () => {
    it('arquivos de ui e icons importam só react, react-dom, @base-ui/react/* e a própria base', () => {
        // Arrange
        const arquivos = arquivosDaBase();

        // Act
        const violacoes = arquivos.flatMap((arquivo) =>
            importacoesProibidas(arquivo, readFileSync(join(RAIZ_FRONTEND, arquivo), 'utf8')).map(
                (origem) => `${arquivo}: ${origem}`,
            ),
        );

        // Assert
        expect(arquivos).toContain('src/components/ui/Botao.tsx');
        expect(arquivos).toContain('src/components/icons/Icones.tsx');
        expect(violacoes).toEqual([]);
    });

    it.each([
        ['alias da fundação', "import { ClienteApi } from '@/api/ClienteApi';", '@/api/ClienteApi'],
        [
            'relativa para a sessão',
            "import { useSessao } from '../../session/ProvedorSessao';",
            '../../session/ProvedorSessao',
        ],
        [
            'parte pública de módulo',
            "import { x } from '@modules/x/publico';",
            '@modules/x/publico',
        ],
        [
            'componente da fundação ao lado',
            "export { MensagemErro } from '../MensagemErro';",
            '../MensagemErro',
        ],
        ['raiz do Base UI', "import { Menu } from '@base-ui/react';", '@base-ui/react'],
        ['pacote fora da lista', "const z = await import('zod');", 'zod'],
    ])('caso negativo recusado: %s', (_caso, linha, origem) => {
        // Arrange
        const conteudo = `import { useId } from 'react';\n${linha}\n`;

        // Act
        const violacoes = importacoesProibidas('src/components/ui/Botao.tsx', conteudo);

        // Assert
        expect(violacoes).toEqual([origem]);
    });

    it('importações permitidas não são apontadas', () => {
        // Arrange
        const conteudo = [
            "import { useId, type ReactNode } from 'react';",
            "import { createPortal } from 'react-dom';",
            "import { Menu } from '@base-ui/react/menu';",
            "import { IconeMenu } from '../icons/Icones';",
            "import { Botao } from './Botao';",
            "export type { FaixaLargura } from './useFaixaLargura';",
        ].join('\n');

        // Act
        const violacoes = importacoesProibidas('src/components/ui/Exemplo.tsx', conteudo);

        // Assert
        expect(violacoes).toEqual([]);
    });
});
