import { act, fireEvent, render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it, vi } from 'vitest';
import { ErroApi } from '../api/categoriasErro';
import { FetchSimulado, json, problema } from '../api/simulacaoFetch';
import { montarAplicacao, ROTAS, TENANT, USUARIO_A } from '../app/aplicacaoTeste';
import { AvisoNovaVersao } from './AvisoNovaVersao';
import { FormularioEntrada } from './FormularioEntrada';
import { ListaPermissoes } from './ListaPermissoes';
import { textoValidadeSessao } from './ValidadeSessao';

describe('componentes (T202)', () => {
    it('ValidadeSessao no fuso do navegador, sem contagem regressiva', () => {
        const agora = new Date('2026-11-24T15:00:00Z');
        expect(textoValidadeSessao('2026-11-24T21:35:00Z', 30, agora)).toBe(
            'Sessão válida até 18:35, ou após 30 min sem uso.',
        );
        expect(textoValidadeSessao('2026-11-25T07:35:00Z', 30, agora)).toBe(
            'Sessão válida até 25/11 às 04:35, ou após 30 min sem uso.',
        );
    });

    it('ListaPermissoes: "descrição — código" na ordem recebida', () => {
        render(
            <ListaPermissoes
                detalhes={[
                    { code: 'b.x', description: 'Segunda' },
                    { code: 'a.x', description: 'Primeira' },
                ]}
            />,
        );
        expect(screen.getAllByRole('listitem').map((item) => item.textContent)).toEqual([
            'Segunda — b.x',
            'Primeira — a.x',
        ]);
    });

    it('AvisoNovaVersao: não modal, com "Recarregar"', async () => {
        const recarregar = vi.fn();
        render(<AvisoNovaVersao aoRecarregar={recarregar} />);
        expect(screen.getByRole('status').textContent).toContain('Nova versão disponível');
        expect(screen.queryByRole('dialog')).toBeNull();
        await userEvent.click(screen.getByRole('button', { name: 'Recarregar' }));
        expect(recarregar).toHaveBeenCalledTimes(1);
    });

    it('429: mensagem a partir de Retry-After e botão desabilitado até o prazo, liberado sem reenvio', async () => {
        vi.useFakeTimers();
        const aoEnviar = vi.fn(() =>
            Promise.resolve(
                new ErroApi({
                    categoria: 'muitasTentativas',
                    status: 429,
                    retryAfterSegundos: 120,
                }),
            ),
        );
        render(<FormularioEntrada idBase="t" aoEnviar={aoEnviar} />);
        fireEvent.change(screen.getByLabelText('Email'), { target: { value: 'a@b.c' } });
        fireEvent.change(screen.getByLabelText('Senha'), { target: { value: 'x' } });

        await act(async () => {
            fireEvent.submit(screen.getByRole('button', { name: 'Entrar' }));
            await Promise.resolve();
        });

        expect(screen.getByRole('alert').textContent).toBe(
            'Muitas tentativas. Tente novamente em cerca de 2 minuto(s).',
        );
        const botao = screen.getByRole<HTMLButtonElement>('button', { name: 'Entrar' });
        expect(botao.disabled).toBe(true);
        act(() => {
            vi.advanceTimersByTime(119_000);
        });
        expect(botao.disabled).toBe(true);
        act(() => {
            vi.advanceTimersByTime(1_000);
        });
        expect(botao.disabled).toBe(false);
        expect(aoEnviar).toHaveBeenCalledTimes(1);
    });

    it('AreaProtegida: hidden + inert na casca inteira antes de showModal', async () => {
        const estadoNoShowModal: { hidden: boolean; inert: boolean; partes: number }[] = [];
        vi.spyOn(HTMLDialogElement.prototype, 'showModal').mockImplementation(function (
            this: HTMLDialogElement,
        ) {
            const area = document.querySelector<HTMLElement>('[data-area-protegida]');
            estadoNoShowModal.push({
                hidden: area?.hasAttribute('hidden') ?? false,
                inert: area?.hasAttribute('inert') ?? false,
                partes: area?.querySelectorAll('header, nav, main').length ?? 0,
            });
            this.setAttribute('open', '');
        });
        const simulado = new FetchSimulado()
            .sempre(ROTAS.tenant, () => json(200, TENANT))
            .responder(ROTAS.me, json(200, USUARIO_A))
            .responder(ROTAS.contexto, problema(401, 'AUTH_REQUIRED'));
        montarAplicacao(simulado);

        await waitFor(() => {
            expect(estadoNoShowModal).toHaveLength(1);
        });
        expect(estadoNoShowModal[0]).toEqual({ hidden: true, inert: true, partes: 3 });
    });
});
