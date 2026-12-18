// Preparação comum dos testes de componente (Vitest + jsdom). Não entra no build: só o
// `vitest.config.ts` a referencia.
import { cleanup } from '@testing-library/react';
import { afterEach, beforeEach, vi } from 'vitest';

// Fuso fixo: a validade da sessão é exibida no fuso do navegador (ui.md §2.2).
process.env.TZ = 'America/Sao_Paulo';

/** Largura simulada da janela, lida pelo `matchMedia` falso (faixas de G38). */
let larguraSimulada = 1280;
const ouvintesMidia = new Set<() => void>();

/** Define a largura simulada e avisa as consultas de mídia registradas. */
export function definirLarguraJanela(largura: number): void {
    larguraSimulada = largura;
    for (const ouvinte of ouvintesMidia) {
        ouvinte();
    }
}

function avaliarConsulta(consulta: string): boolean {
    const minimo = /min-width:\s*(\d+)px/.exec(consulta);
    return minimo?.[1] === undefined ? false : larguraSimulada >= Number(minimo[1]);
}

// Testes de scripts e de arquitetura rodam em `node` (G51), sem `window` nem DOM.
if (typeof window !== 'undefined') {
    Object.defineProperty(window, 'matchMedia', {
        configurable: true,
        value: (consulta: string): MediaQueryList => {
            const lista = {
                media: consulta,
                get matches() {
                    return avaliarConsulta(consulta);
                },
                onchange: null,
                addEventListener: (_tipo: string, ouvinte: () => void) =>
                    ouvintesMidia.add(ouvinte),
                removeEventListener: (_tipo: string, ouvinte: () => void) =>
                    ouvintesMidia.delete(ouvinte),
                addListener: (ouvinte: () => void) => ouvintesMidia.add(ouvinte),
                removeListener: (ouvinte: () => void) => ouvintesMidia.delete(ouvinte),
                dispatchEvent: () => false,
            };
            return lista as unknown as MediaQueryList;
        },
    });

    // jsdom não implementa a camada superior do <dialog>: `showModal`/`close` só alternam `open`.
    if (typeof HTMLDialogElement.prototype.showModal !== 'function') {
        HTMLDialogElement.prototype.showModal = function showModal(this: HTMLDialogElement) {
            this.setAttribute('open', '');
        };
    }
    if (typeof HTMLDialogElement.prototype.close !== 'function') {
        HTMLDialogElement.prototype.close = function close(this: HTMLDialogElement) {
            this.removeAttribute('open');
        };
    }
}

const NOMES_ARMAZENAMENTO = ['localStorage', 'sessionStorage', 'indexedDB'] as const;
const restauracoesArmazenamento: (() => void)[] = [];

/**
 * Faz `localStorage`, `sessionStorage` e `indexedDB` registrarem qualquer acesso (e falharem)
 * até o fim do teste (NFR-012, D36). Devolve a lista de acessos para o teste conferir vazia.
 */
export function vigiarArmazenamento(): string[] {
    const acessos: string[] = [];
    for (const nome of NOMES_ARMAZENAMENTO) {
        const original = Object.getOwnPropertyDescriptor(window, nome);
        Object.defineProperty(window, nome, {
            configurable: true,
            get() {
                acessos.push(nome);
                throw new Error(`${nome} não deve ser acessado (NFR-012).`);
            },
        });
        restauracoesArmazenamento.push(() => {
            if (original === undefined) {
                Reflect.deleteProperty(window, nome);
            } else {
                Object.defineProperty(window, nome, original);
            }
        });
    }
    return acessos;
}

beforeEach(() => {
    definirLarguraJanela(1280);
});

afterEach(() => {
    for (const restaurar of restauracoesArmazenamento.splice(0)) {
        restaurar();
    }
    cleanup();
    vi.useRealTimers();
    vi.restoreAllMocks();
    vi.unstubAllGlobals();
});
