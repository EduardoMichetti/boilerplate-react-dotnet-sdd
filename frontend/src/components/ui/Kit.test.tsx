import { act, render, screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { useState } from 'react';
import { describe, expect, it, vi } from 'vitest';
import { Botao } from './Botao';
import { Campo } from './Campo';
import { Cartao } from './Cartao';
import { DialogoConfirmacao } from './DialogoConfirmacao';
import { EstadoVazio } from './EstadoVazio';
import { Paginacao } from './Paginacao';
import { Selecao } from './Selecao';
import { SeloSituacao } from './SeloSituacao';
import { Tabela, type ColunaTabela } from './Tabela';

describe('kit visual: Botao', () => {
    it('padrão é primário e do tipo button', () => {
        // Arrange
        render(<Botao>Salvar</Botao>);

        // Act
        const botao = screen.getByRole('button', { name: 'Salvar' });

        // Assert
        expect(botao.getAttribute('type')).toBe('button');
        expect(botao.classList.contains('botao-primario')).toBe(true);
    });

    it.each([
        ['secundaria', 'botao-secundario'],
        ['clara', 'botao-claro'],
        ['icone', 'botao-icone'],
    ] as const)('variante %s usa a classe %s e mantém classes extras', (variante, classe) => {
        // Arrange
        render(
            <Botao variante={variante} className="mt-2">
                Ação
            </Botao>,
        );

        // Act
        const botao = screen.getByRole('button', { name: 'Ação' });

        // Assert
        expect(botao.classList.contains(classe)).toBe(true);
        expect(botao.classList.contains('mt-2')).toBe(true);
    });

    it('type submit explícito e disabled chegam ao elemento nativo', async () => {
        // Arrange
        const aoClicar = vi.fn();
        render(
            <Botao type="submit" disabled onClick={aoClicar}>
                Entrar
            </Botao>,
        );
        const botao = screen.getByRole<HTMLButtonElement>('button', { name: 'Entrar' });

        // Act
        await userEvent.click(botao);

        // Assert
        expect(botao.type).toBe('submit');
        expect(botao.disabled).toBe(true);
        expect(aoClicar).not.toHaveBeenCalled();
    });
});

describe('kit visual: Campo e Selecao', () => {
    it('Campo sem ajuda nem erro: rótulo associado, sem aria-describedby nem aria-invalid', () => {
        // Arrange
        render(<Campo id="nome" rotulo="Nome" />);

        // Act
        const campo = screen.getByLabelText('Nome');

        // Assert
        expect(campo.tagName).toBe('INPUT');
        expect(campo.classList.contains('campo')).toBe(true);
        expect(campo.hasAttribute('aria-describedby')).toBe(false);
        expect(campo.hasAttribute('aria-invalid')).toBe(false);
    });

    it('Campo com ajuda e erro: os dois ligados por aria-describedby e aria-invalid', () => {
        // Arrange
        render(
            <Campo
                id="email"
                rotulo="Email"
                type="email"
                ajuda="Usado para entrar."
                erro="Informe um email válido."
            />,
        );

        // Act
        const campo = screen.getByLabelText('Email');
        const descricoes = (campo.getAttribute('aria-describedby') ?? '')
            .split(' ')
            .map((id) => document.getElementById(id)?.textContent);

        // Assert
        expect(campo.getAttribute('type')).toBe('email');
        expect(campo.getAttribute('aria-invalid')).toBe('true');
        expect(descricoes).toEqual(['Usado para entrar.', 'Informe um email válido.']);
    });

    it('Selecao: select nativo com rótulo, opções e valor controlado', async () => {
        // Arrange
        const aoMudar = vi.fn();
        render(
            <Selecao
                id="tema"
                rotulo="Tema"
                value="sistema"
                onChange={(evento) => {
                    aoMudar(evento.target.value);
                }}
                opcoes={[
                    { valor: 'sistema', rotulo: 'Sistema' },
                    { valor: 'claro', rotulo: 'Claro' },
                ]}
            />,
        );
        const selecao = screen.getByRole<HTMLSelectElement>('combobox', { name: 'Tema' });

        // Act
        await userEvent.selectOptions(selecao, 'claro');

        // Assert
        expect(selecao.tagName).toBe('SELECT');
        expect(
            within(selecao)
                .getAllByRole('option')
                .map((opcao) => opcao.textContent),
        ).toEqual(['Sistema', 'Claro']);
        expect(aoMudar).toHaveBeenCalledWith('claro');
    });
});

describe('kit visual: Cartao, Tabela, SeloSituacao e EstadoVazio', () => {
    it('Cartao com título vira região nomeada pelo título', () => {
        // Arrange
        render(
            <Cartao titulo="Dados da conta">
                <p>Conteúdo</p>
            </Cartao>,
        );

        // Act
        const regiao = screen.getByRole('region', { name: 'Dados da conta' });

        // Assert
        expect(within(regiao).getByRole('heading', { name: 'Dados da conta' })).toBeTruthy();
        expect(within(regiao).getByText('Conteúdo')).toBeTruthy();
    });

    it('Tabela: legenda, cabeçalhos de coluna e cabeçalho de linha', () => {
        // Arrange
        interface Linha {
            id: string;
            nome: string;
            perfil: string;
        }
        const colunas: ColunaTabela<Linha>[] = [
            { id: 'nome', titulo: 'Nome', conteudo: (linha) => linha.nome, cabecalhoLinha: true },
            { id: 'perfil', titulo: 'Perfil', conteudo: (linha) => linha.perfil },
        ];

        // Act
        render(
            <Tabela
                legenda="Contas"
                colunas={colunas}
                linhas={[
                    { id: '1', nome: 'Ana', perfil: 'Administrador' },
                    { id: '2', nome: 'Bia', perfil: 'Usuário' },
                ]}
                chaveLinha={(linha) => linha.id}
            />,
        );

        // Assert
        const tabela = screen.getByRole('table', { name: 'Contas' });
        const cabecalhos = within(tabela).getAllByRole('columnheader');
        expect(
            cabecalhos.map((celula) => [celula.textContent, celula.getAttribute('scope')]),
        ).toEqual([
            ['Nome', 'col'],
            ['Perfil', 'col'],
        ]);
        const cabecalhosLinha = within(tabela).getAllByRole('rowheader');
        expect(
            cabecalhosLinha.map((celula) => [celula.textContent, celula.getAttribute('scope')]),
        ).toEqual([
            ['Ana', 'row'],
            ['Bia', 'row'],
        ]);
        expect(
            within(tabela)
                .getAllByRole('cell')
                .map((celula) => celula.textContent),
        ).toEqual(['Administrador', 'Usuário']);
    });

    it.each(['neutro', 'sucesso', 'aviso', 'perigo', 'info'] as const)(
        'SeloSituacao (%s) mostra o texto, não só a cor',
        (tom) => {
            // Arrange
            render(<SeloSituacao tom={tom}>Bloqueada</SeloSituacao>);

            // Act
            const selo = screen.getByText('Bloqueada');

            // Assert
            expect(selo.textContent).toBe('Bloqueada');
            expect(selo.className).not.toBe('');
        },
    );

    it('EstadoVazio: título, descrição e ação', () => {
        // Arrange
        render(
            <EstadoVazio titulo="Nenhuma conta encontrada" acao={<Botao>Limpar busca</Botao>}>
                Ajuste a busca ou os filtros.
            </EstadoVazio>,
        );

        // Act
        const titulo = screen.getByText('Nenhuma conta encontrada');

        // Assert
        expect(titulo).toBeTruthy();
        expect(screen.getByText('Ajuste a busca ou os filtros.')).toBeTruthy();
        expect(screen.getByRole('button', { name: 'Limpar busca' })).toBeTruthy();
    });
});

describe('kit visual: Paginacao', () => {
    it.each([
        [1, 3, true, false],
        [2, 3, false, false],
        [3, 3, false, true],
        [1, 1, true, true],
    ])(
        'página %i de %i: anterior desabilitada = %s, próxima desabilitada = %s',
        (pagina, total, anteriorDesabilitada, proximaDesabilitada) => {
            // Arrange
            render(<Paginacao pagina={pagina} totalPaginas={total} aoMudar={vi.fn()} />);

            // Act
            const navegacao = screen.getByRole('navigation', { name: 'Paginação' });

            // Assert
            expect(
                within(navegacao).getByText(`Página ${String(pagina)} de ${String(total)}`),
            ).toBeTruthy();
            expect(
                within(navegacao).getByRole<HTMLButtonElement>('button', { name: 'Anterior' })
                    .disabled,
            ).toBe(anteriorDesabilitada);
            expect(
                within(navegacao).getByRole<HTMLButtonElement>('button', { name: 'Próxima' })
                    .disabled,
            ).toBe(proximaDesabilitada);
        },
    );

    it('anterior e próxima pedem a página vizinha', async () => {
        // Arrange
        const aoMudar = vi.fn();
        render(<Paginacao pagina={2} totalPaginas={3} aoMudar={aoMudar} />);

        // Act
        await userEvent.click(screen.getByRole('button', { name: 'Próxima' }));
        await userEvent.click(screen.getByRole('button', { name: 'Anterior' }));

        // Assert
        expect(aoMudar.mock.calls).toEqual([[3], [1]]);
    });
});

/** Gatilho que abre o diálogo e o fecha nos dois botões, como uma tela faria. */
function CenarioDialogo({
    pendente = false,
    aoConfirmar = vi.fn(),
}: {
    pendente?: boolean;
    aoConfirmar?: () => void;
}) {
    const [aberto, definirAberto] = useState(false);
    return (
        <>
            <Botao
                onClick={() => {
                    definirAberto(true);
                }}
            >
                Bloquear conta
            </Botao>
            <DialogoConfirmacao
                aberto={aberto}
                titulo="Bloquear Ana?"
                rotuloConfirmar="Bloquear"
                pendente={pendente}
                aoConfirmar={aoConfirmar}
                aoCancelar={() => {
                    definirAberto(false);
                }}
            >
                As sessões de Ana serão encerradas.
            </DialogoConfirmacao>
        </>
    );
}

describe('kit visual: DialogoConfirmacao', () => {
    it('fechado não monta o diálogo', () => {
        // Arrange
        render(<CenarioDialogo />);

        // Act
        const dialogo = screen.queryByRole('dialog');

        // Assert
        expect(dialogo).toBeNull();
    });

    it('aberto: <dialog> modal nomeado pelo título, com a descrição e foco inicial em Cancelar', async () => {
        // Arrange
        const showModal = vi.spyOn(HTMLDialogElement.prototype, 'showModal');
        render(<CenarioDialogo />);

        // Act
        await userEvent.click(screen.getByRole('button', { name: 'Bloquear conta' }));

        // Assert
        const dialogo = screen.getByRole('dialog', { name: 'Bloquear Ana?' });
        expect(dialogo.tagName).toBe('DIALOG');
        expect(showModal).toHaveBeenCalledTimes(1);
        expect(within(dialogo).getByText('As sessões de Ana serão encerradas.')).toBeTruthy();
        expect(document.activeElement).toBe(
            within(dialogo).getByRole('button', { name: 'Cancelar' }),
        );
    });

    it('Esc cancela e o foco volta ao gatilho', async () => {
        // Arrange
        render(<CenarioDialogo />);
        const gatilho = screen.getByRole('button', { name: 'Bloquear conta' });
        await userEvent.click(gatilho);
        const dialogo = screen.getByRole('dialog');
        const esc = new Event('cancel', { cancelable: true });

        // Act
        act(() => {
            dialogo.dispatchEvent(esc);
        });

        // Assert
        expect(esc.defaultPrevented).toBe(true);
        expect(screen.queryByRole('dialog')).toBeNull();
        expect(document.activeElement).toBe(gatilho);
    });

    it('Cancelar fecha sem confirmar e devolve o foco ao gatilho', async () => {
        // Arrange
        const aoConfirmar = vi.fn();
        render(<CenarioDialogo aoConfirmar={aoConfirmar} />);
        const gatilho = screen.getByRole('button', { name: 'Bloquear conta' });
        await userEvent.click(gatilho);

        // Act
        await userEvent.click(screen.getByRole('button', { name: 'Cancelar' }));

        // Assert
        expect(aoConfirmar).not.toHaveBeenCalled();
        expect(screen.queryByRole('dialog')).toBeNull();
        expect(document.activeElement).toBe(gatilho);
    });

    it('Confirmar chama aoConfirmar uma vez', async () => {
        // Arrange
        const aoConfirmar = vi.fn();
        render(<CenarioDialogo aoConfirmar={aoConfirmar} />);
        await userEvent.click(screen.getByRole('button', { name: 'Bloquear conta' }));

        // Act
        await userEvent.click(screen.getByRole('button', { name: 'Bloquear' }));

        // Assert
        expect(aoConfirmar).toHaveBeenCalledTimes(1);
    });

    it('pendente: Esc e Cancelar não fecham e os botões ficam desabilitados', async () => {
        // Arrange
        render(<CenarioDialogo pendente />);
        await userEvent.click(screen.getByRole('button', { name: 'Bloquear conta' }));
        const dialogo = screen.getByRole('dialog');
        const esc = new Event('cancel', { cancelable: true });

        // Act
        act(() => {
            dialogo.dispatchEvent(esc);
        });

        // Assert
        expect(esc.defaultPrevented).toBe(true);
        expect(screen.getByRole('dialog')).toBeTruthy();
        expect(
            within(dialogo).getByRole<HTMLButtonElement>('button', { name: 'Cancelar' }).disabled,
        ).toBe(true);
        expect(
            within(dialogo).getByRole<HTMLButtonElement>('button', { name: 'Bloquear' }).disabled,
        ).toBe(true);
    });
});
