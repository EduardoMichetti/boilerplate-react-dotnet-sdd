import { act, screen, waitFor } from '@testing-library/react';
import { describe, expect, it, vi } from 'vitest';
import { FetchSimulado, json, problema } from '../api/simulacaoFetch';
import { montarAplicacao, ROTAS, TENANT, USUARIO_A } from '../app/aplicacaoTeste';
import { haNovaVersao, ID_BUILD_EMBUTIDO } from './idBuild';
import { instalarRecargaUnica } from './recargaUnica';

function dispararPreloadError(): Event {
    const evento = new Event('vite:preloadError', { cancelable: true });
    window.dispatchEvent(evento);
    return evento;
}

describe('atualização (T205)', () => {
    it('buildId diferente indica nova versão; em desenvolvimento não compara', () => {
        expect(ID_BUILD_EMBUTIDO).toBe('teste');
        expect(haNovaVersao('outro', false)).toBe(true);
        expect(haNovaVersao('teste', false)).toBe(false);
        expect(haNovaVersao('outro', true)).toBe(false);
    });

    it('recarga única: recarrega uma vez se a navegação atual não for recarga', () => {
        const recarregar = vi.fn();
        const aoImpedir = vi.fn();
        const remover = instalarRecargaUnica({
            suspensa: () => false,
            aoSuspender: vi.fn(),
            aoImpedir,
            recarregar,
            ehRecarga: () => false,
        });

        const evento = dispararPreloadError();

        expect(evento.defaultPrevented).toBe(true);
        expect(recarregar).toHaveBeenCalledTimes(1);
        expect(aoImpedir).not.toHaveBeenCalled();
        remover();
    });

    it('recarga única: se já é recarga, não recarrega e mostra indisponibilidade com "Recarregar"', () => {
        const recarregar = vi.fn();
        const aoImpedir = vi.fn();
        const remover = instalarRecargaUnica({
            suspensa: () => false,
            aoSuspender: vi.fn(),
            aoImpedir,
            recarregar,
            ehRecarga: () => true,
        });

        dispararPreloadError();

        expect(recarregar).not.toHaveBeenCalled();
        expect(aoImpedir).toHaveBeenCalledTimes(1);
        remover();
    });

    it('recarga única suspensa em reautenticando: mostra o aviso de nova versão', async () => {
        const simulado = new FetchSimulado()
            .sempre(ROTAS.tenant, () => json(200, TENANT))
            .responder(ROTAS.me, json(200, USUARIO_A))
            .responder(ROTAS.contexto, problema(401, 'AUTH_REQUIRED'));
        montarAplicacao(simulado);
        await screen.findByRole('dialog', { name: 'Entre novamente' });

        act(() => {
            dispararPreloadError();
        });

        await waitFor(() => {
            expect(screen.getByText('Nova versão disponível')).toBeTruthy();
        });
        expect(screen.getByRole('dialog', { name: 'Entre novamente' })).toBeTruthy();
    });
});
