import { act, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import {
    adiada,
    FetchSimulado,
    json,
    problema,
    semConteudo,
    TRACE_ID,
} from '../api/simulacaoFetch';
import {
    CanalFalso,
    caminhoAtual,
    contextoDe,
    esperarContexto,
    LOGIN,
    montarAplicacao,
    ROTAS,
    simularSessaoA,
    TENANT,
    TOKEN,
    USUARIO_A,
    USUARIO_B,
} from '../app/aplicacaoTeste';
import { vigiarArmazenamento } from '../preparacaoTestes';
import {
    TRANSICOES,
    transicionar,
    distinguirAutenticado,
    type EstadoSessao,
} from './estadosSessao';

const MENSAGEM_DIALOGO = 'Sua sessão foi encerrada. Entre novamente para continuar.';

function dialogo(): HTMLElement {
    return screen.getByRole('dialog', { name: 'Entre novamente' });
}

function areaProtegida(): HTMLElement {
    const area = document.querySelector<HTMLElement>('[data-area-protegida]');
    if (area === null) {
        throw new Error('Área protegida ausente.');
    }
    return area;
}

async function entrarNoDialogo(email = USUARIO_A.email): Promise<void> {
    const caixa = within(dialogo());
    await userEvent.type(caixa.getByLabelText('Email'), email);
    await userEvent.type(caixa.getByLabelText('Senha'), 'segredo');
    await userEvent.click(caixa.getByRole('button', { name: 'Entrar' }));
}

/** Sessão A carregada; o próximo `/context` responde 401 e abre o diálogo. */
async function abrirDialogoPorContexto401(simulado: FetchSimulado) {
    simulado
        .sempre(ROTAS.tenant, () => json(200, TENANT))
        .responder(ROTAS.me, json(200, USUARIO_A))
        .responder(ROTAS.contexto, problema(401, 'AUTH_REQUIRED'));
    const montado = montarAplicacao(simulado);
    await screen.findByRole('dialog', { name: 'Entre novamente' });
    return montado;
}

describe('máquina de estados (data-model §9)', () => {
    const tenant = TENANT;
    const usuario = USUARIO_A;

    it('segue a tabela de transições e ignora as não previstas', () => {
        const carregando: EstadoSessao = { tipo: 'carregando' };
        const autenticado = transicionar(carregando, { tipo: 'sessaoAberta', tenant, usuario });
        expect(autenticado.tipo).toBe('autenticado');
        const reautenticando = transicionar(autenticado, { tipo: 'sessaoEncerrada' });
        expect(reautenticando).toEqual({ tipo: 'reautenticando', tenant, usuario });
        expect(transicionar(reautenticando, { tipo: 'sessaoRestaurada', usuario }).tipo).toBe(
            'autenticado',
        );
        expect(transicionar(reautenticando, { tipo: 'empresaIndisponivel' }).tipo).toBe(
            'empresaIndisponivel',
        );
        expect(transicionar(reautenticando, { tipo: 'semSessao', tenant }).tipo).toBe('anonimo');
        // indisponivel só sai por nova carga manual.
        const indisponivel = transicionar(carregando, { tipo: 'falhaCarga', traceId: TRACE_ID });
        expect(transicionar(indisponivel, { tipo: 'sessaoAberta', tenant, usuario })).toBe(
            indisponivel,
        );
        expect(transicionar(indisponivel, { tipo: 'carregar' }).tipo).toBe('carregando');
        // anonimo não entra em reautenticando.
        const anonimo = transicionar(carregando, { tipo: 'semSessao', tenant });
        expect(transicionar(anonimo, { tipo: 'sessaoEncerrada' })).toBe(anonimo);
        expect(TRANSICOES.empresaIndisponivel).toEqual(
            expect.arrayContaining(['anonimo', 'reautenticando']),
        );
    });

    it('autenticado e semPermissaoContexto são distinguidos pelo resultado da consulta de /context', () => {
        expect(distinguirAutenticado('sucesso')).toBe('autenticado');
        expect(distinguirAutenticado('semPermissao')).toBe('semPermissaoContexto');
    });
});

describe('ProvedorSessao (T201)', () => {
    let armazenamento: string[];

    beforeEach(() => {
        armazenamento = vigiarArmazenamento();
    });

    afterEach(() => {
        expect(armazenamento).toEqual([]);
    });

    it('carregando → indisponivel com referência; "Tentar novamente" refaz a carga uma vez por clique', async () => {
        const simulado = new FetchSimulado()
            .responder(ROTAS.tenant, problema(503, 'DEPENDENCY_UNAVAILABLE'), json(200, TENANT))
            .responder(ROTAS.me, problema(401, 'AUTH_REQUIRED'));
        montarAplicacao(simulado, '/contexto');

        expect(await screen.findByRole('heading', { name: 'Serviço indisponível' })).toBeTruthy();
        expect(screen.getByText(TRACE_ID)).toBeTruthy();
        await new Promise((resolver) => setTimeout(resolver, 30));
        expect(simulado.chamadasDe(ROTAS.tenant)).toHaveLength(1);

        await userEvent.click(screen.getByRole('button', { name: 'Tentar novamente' }));

        expect(await screen.findByRole('heading', { name: 'Entrar' })).toBeTruthy();
        expect(simulado.chamadasDe(ROTAS.tenant)).toHaveLength(2);
    });

    it('/me 401 na carga → anonimo em /entrar, sem aviso e sem parâmetro de retorno', async () => {
        const simulado = new FetchSimulado()
            .sempre(ROTAS.tenant, () => json(200, TENANT))
            .responder(ROTAS.me, problema(401, 'AUTH_REQUIRED'));
        montarAplicacao(simulado, '/contexto');

        expect(await screen.findByRole('heading', { name: 'Entrar' })).toBeTruthy();
        expect(caminhoAtual()).toBe('/entrar');
        expect(screen.queryByText('Sua sessão foi encerrada.')).toBeNull();
        expect(simulado.chamadasDe(ROTAS.contexto)).toHaveLength(0);
    });

    it('/me 200 + /context 200 → autenticado; /context 403 → semPermissaoContexto', async () => {
        montarAplicacao(simularSessaoA());
        await esperarContexto();
        expect(screen.getByText('Consultar o próprio contexto de acesso')).toBeTruthy();
    });

    it('/context 403 com /me 200 → sem permissão de contexto, só Sair', async () => {
        const simulado = new FetchSimulado()
            .sempre(ROTAS.tenant, () => json(200, TENANT))
            .responder(ROTAS.me, json(200, USUARIO_A))
            .responder(ROTAS.contexto, problema(403, 'TENANT_ACCESS_DENIED'));
        montarAplicacao(simulado);

        expect(
            await screen.findByText('Sua conta não tem permissão para ver o contexto de acesso.'),
        ).toBeTruthy();
        expect(screen.getByRole('button', { name: 'Sair' })).toBeTruthy();
    });

    it('/me 409 TENANT_UNAVAILABLE na carga → empresa indisponível', async () => {
        const simulado = new FetchSimulado()
            .sempre(ROTAS.tenant, () => json(200, TENANT))
            .responder(ROTAS.me, problema(409, 'TENANT_UNAVAILABLE'));
        montarAplicacao(simulado);

        expect(await screen.findByText('Empresa indisponível no momento.')).toBeTruthy();
    });

    it('revalidação de /me 200 da mesma conta → invalida as consultas ativas (relidas), sem descarte', async () => {
        const simulado = simularSessaoA().sempre(ROTAS.me, () => json(200, USUARIO_A));
        const { clienteConsultas } = montarAplicacao(simulado);
        await esperarContexto();
        const limpar = vi.spyOn(clienteConsultas, 'clear');
        const invalidar = vi.spyOn(clienteConsultas, 'invalidateQueries');

        act(() => {
            window.dispatchEvent(new Event('focus'));
        });

        await waitFor(() => {
            expect(simulado.chamadasDe(ROTAS.contexto)).toHaveLength(2);
        });
        expect(invalidar).toHaveBeenCalled();
        expect(limpar).not.toHaveBeenCalled();
    });

    it('401 em aba autenticada → reautenticando: casca escondida e inerte, estado preservado', async () => {
        const simulado = new FetchSimulado();
        await abrirDialogoPorContexto401(simulado);

        expect(areaProtegida().hidden).toBe(true);
        expect(areaProtegida().hasAttribute('inert')).toBe(true);
        expect(within(areaProtegida()).getByRole('banner', { hidden: true })).toBeTruthy();
        expect(within(dialogo()).getByText(MENSAGEM_DIALOGO)).toBeTruthy();
        expect(within(dialogo()).getByText(TENANT.displayName)).toBeTruthy();
    });

    it('mesma conta no diálogo → restaura, repete a leitura pendente uma vez e revalida /context', async () => {
        const simulado = new FetchSimulado();
        await abrirDialogoPorContexto401(simulado);
        simulado
            .responder(ROTAS.token, json(200, TOKEN))
            .responder(ROTAS.login, json(201, LOGIN))
            .responder(ROTAS.me, json(200, USUARIO_A))
            .sempre(ROTAS.contexto, () => json(200, contextoDe(USUARIO_A)));

        await entrarNoDialogo();

        await esperarContexto();
        expect(screen.queryByRole('dialog')).toBeNull();
        expect(areaProtegida().hidden).toBe(false);
        expect(areaProtegida().hasAttribute('inert')).toBe(false);
        expect(simulado.chamadasDe(ROTAS.contexto)).toHaveLength(2);
        expect(simulado.chamadasDe(ROTAS.login)).toHaveLength(1);
    });

    it('outra conta no diálogo → descarta (clear) e mostra o contexto da nova conta', async () => {
        const simulado = new FetchSimulado();
        const { clienteConsultas } = await abrirDialogoPorContexto401(simulado);
        const limpar = vi.spyOn(clienteConsultas, 'clear');
        simulado
            .responder(ROTAS.token, json(200, TOKEN))
            .responder(ROTAS.login, json(201, LOGIN))
            .responder(ROTAS.me, json(200, USUARIO_B))
            .sempre(ROTAS.contexto, () => json(200, contextoDe(USUARIO_B)));

        await entrarNoDialogo(USUARIO_B.email);

        await esperarContexto(USUARIO_B);
        expect(limpar).toHaveBeenCalled();
        expect(screen.queryByText(USUARIO_A.displayName, { exact: false })).toBeNull();
        expect(caminhoAtual()).toBe('/contexto');
    });

    it('"Sair" no diálogo → /entrar sem chamar o servidor e sem mensagem entre abas', async () => {
        const simulado = new FetchSimulado();
        const { clienteConsultas } = await abrirDialogoPorContexto401(simulado);
        const limpar = vi.spyOn(clienteConsultas, 'clear');

        await userEvent.click(within(dialogo()).getByRole('button', { name: 'Sair' }));

        expect(await screen.findByRole('heading', { name: 'Entrar' })).toBeTruthy();
        expect(simulado.chamadasDe(ROTAS.logout)).toHaveLength(0);
        expect(CanalFalso.enviadas).toEqual([]);
        expect(limpar).toHaveBeenCalled();
    });

    it.each([
        ['204', semConteudo(), null],
        ['401', problema(401, 'AUTH_REQUIRED'), 'Sua sessão foi encerrada.'],
    ])(
        'logout %s → anonimo e { tipo: "logout" } no canal bps-sessao',
        async (_rotulo, resposta, aviso) => {
            const simulado = simularSessaoA()
                .responder(ROTAS.token, json(200, TOKEN))
                .responder(ROTAS.logout, resposta);
            const { clienteConsultas } = montarAplicacao(simulado);
            await esperarContexto();
            const limpar = vi.spyOn(clienteConsultas, 'clear');

            await userEvent.click(screen.getByRole('button', { name: 'Sair' }));

            expect(await screen.findByRole('heading', { name: 'Entrar' })).toBeTruthy();
            expect(caminhoAtual()).toBe('/entrar');
            expect(CanalFalso.instancias[0]?.nome).toBe('bps-sessao');
            expect(CanalFalso.enviadas).toEqual([{ tipo: 'logout' }]);
            expect(limpar).toHaveBeenCalled();
            if (aviso === null) {
                expect(screen.queryByText('Sua sessão foi encerrada.')).toBeNull();
            } else {
                expect(screen.getByText(aviso)).toBeTruthy();
            }
        },
    );

    it('logout com falha de rede → permanece autenticado com "Tentar sair novamente" e sem mensagem', async () => {
        const simulado = simularSessaoA()
            .responder(ROTAS.token, json(200, TOKEN))
            .responder(ROTAS.logout, new TypeError('rede'));
        montarAplicacao(simulado);
        await esperarContexto();

        await userEvent.click(screen.getByRole('button', { name: 'Sair' }));

        expect(await screen.findByRole('button', { name: 'Tentar sair novamente' })).toBeTruthy();
        expect(screen.getByRole('heading', { name: 'Meu acesso' })).toBeTruthy();
        expect(CanalFalso.enviadas).toEqual([]);
    });

    it('409 TENANT_UNAVAILABLE em chamada autenticada → empresa indisponível sem diálogo, só sair', async () => {
        const simulado = new FetchSimulado()
            .sempre(ROTAS.tenant, () => json(200, TENANT))
            .responder(ROTAS.me, json(200, USUARIO_A))
            .responder(ROTAS.contexto, problema(409, 'TENANT_UNAVAILABLE'));
        montarAplicacao(simulado);

        expect(await screen.findByText('Empresa indisponível no momento.')).toBeTruthy();
        expect(screen.queryByRole('dialog')).toBeNull();
        expect(screen.queryByRole('navigation')).toBeNull();
        expect(screen.getByRole('button', { name: 'Sair' })).toBeTruthy();
    });

    it('mensagem de logout de outra aba → /entrar com "Você saiu em outra aba."', async () => {
        const { clienteConsultas } = montarAplicacao(simularSessaoA());
        await esperarContexto();
        const limpar = vi.spyOn(clienteConsultas, 'clear');

        act(() => {
            CanalFalso.receber({ tipo: 'logout' });
        });

        expect(await screen.findByText('Você saiu em outra aba.')).toBeTruthy();
        expect(caminhoAtual()).toBe('/entrar');
        expect(limpar).toHaveBeenCalled();
        expect(CanalFalso.enviadas).toEqual([]);
    });

    describe('409 SESSION_CONFLICT no diálogo (D38): uma única GET /me, sem novo antiforgery nem novo login', () => {
        async function conflitar(simulado: FetchSimulado, respostaMe: Response | Error) {
            await abrirDialogoPorContexto401(simulado);
            simulado
                .responder(ROTAS.token, json(200, TOKEN))
                .responder(ROTAS.login, problema(409, 'SESSION_CONFLICT'))
                .responder(ROTAS.me, respostaMe);
            const chamadasMeAntes = simulado.chamadasDe(ROTAS.me).length;
            await entrarNoDialogo();
            return chamadasMeAntes;
        }

        function conferirChamadas(simulado: FetchSimulado, chamadasMeAntes: number): void {
            expect(simulado.chamadasDe(ROTAS.me)).toHaveLength(chamadasMeAntes + 1);
            expect(simulado.chamadasDe(ROTAS.token)).toHaveLength(1);
            expect(simulado.chamadasDe(ROTAS.login)).toHaveLength(1);
        }

        it('200 mesma conta → restaura sem diálogo', async () => {
            const simulado = new FetchSimulado();
            simulado.sempre(ROTAS.contexto, () => json(200, contextoDe(USUARIO_A)));
            const antes = await conflitar(simulado, json(200, USUARIO_A));
            await esperarContexto();
            expect(screen.queryByRole('dialog')).toBeNull();
            conferirChamadas(simulado, antes);
        });

        it('200 outra conta → descarta e mostra a nova conta', async () => {
            const simulado = new FetchSimulado();
            simulado.sempre(ROTAS.contexto, () => json(200, contextoDe(USUARIO_B)));
            const antes = await conflitar(simulado, json(200, USUARIO_B));
            await esperarContexto(USUARIO_B);
            conferirChamadas(simulado, antes);
        });

        it('401 → o diálogo permanece com a mensagem de conflito e senha limpa', async () => {
            const simulado = new FetchSimulado();
            const antes = await conflitar(simulado, problema(401, 'AUTH_REQUIRED'));
            expect(
                await within(dialogo()).findByText(
                    'Não foi possível concluir a entrada. Tente novamente.',
                ),
            ).toBeTruthy();
            expect(within(dialogo()).getByLabelText<HTMLInputElement>('Senha').value).toBe('');
            conferirChamadas(simulado, antes);
        });

        it('409 TENANT_UNAVAILABLE → empresa indisponível', async () => {
            const simulado = new FetchSimulado();
            const antes = await conflitar(simulado, problema(409, 'TENANT_UNAVAILABLE'));
            expect(await screen.findByText('Empresa indisponível no momento.')).toBeTruthy();
            expect(screen.queryByRole('dialog')).toBeNull();
            conferirChamadas(simulado, antes);
        });

        it('falha de rede/503 → o diálogo permanece com indisponibilidade e referência', async () => {
            const simulado = new FetchSimulado();
            const antes = await conflitar(simulado, problema(503, 'DEPENDENCY_UNAVAILABLE'));
            expect(
                await within(dialogo()).findByText(
                    'Serviço indisponível no momento. Tente novamente.',
                ),
            ).toBeTruthy();
            expect(within(dialogo()).getByText(TRACE_ID)).toBeTruthy();
            conferirChamadas(simulado, antes);
        });
    });

    it('revalidação por foco, visibilidade e navegação: no máximo uma em andamento', async () => {
        const meLento = adiada();
        const simulado = simularSessaoA().responder(ROTAS.me, meLento.resposta);
        montarAplicacao(simulado);
        await esperarContexto();

        act(() => {
            window.dispatchEvent(new Event('focus'));
            document.dispatchEvent(new Event('visibilitychange'));
            window.dispatchEvent(new Event('focus'));
        });
        await new Promise((resolver) => setTimeout(resolver, 30));

        expect(simulado.chamadasDe(ROTAS.me)).toHaveLength(2);
        meLento.liberar(json(200, USUARIO_A));
        await waitFor(() => {
            expect(simulado.chamadasDe(ROTAS.tenant).length).toBeGreaterThanOrEqual(2);
        });
    });

    it('nenhum temporizador de expiração (setInterval ou setTimeout longo)', async () => {
        const intervalos = vi.spyOn(window, 'setInterval');
        const temporizadores = vi.spyOn(window, 'setTimeout');
        montarAplicacao(simularSessaoA());
        // Sem findBy/waitFor aqui: eles mesmos usam setInterval.
        const texto = `${USUARIO_A.displayName} (${USUARIO_A.email})`;
        for (let i = 0; i < 40 && screen.queryByText(texto) === null; i += 1) {
            await act(async () => {
                await new Promise((resolver) => setTimeout(resolver, 25));
            });
        }
        expect(screen.getByText(texto)).toBeTruthy();

        expect(intervalos).not.toHaveBeenCalled();
        // O único temporizador longo permitido é o coletor de cache da TanStack Query (gcTime padrão,
        // 5 min), que não tem relação com a sessão.
        const coletorCacheQuery = 5 * 60_000;
        const longos = temporizadores.mock.calls.filter(
            ([, atraso]) =>
                typeof atraso === 'number' && atraso >= 60_000 && atraso !== coletorCacheQuery,
        );
        expect(longos).toEqual([]);
    });
});
