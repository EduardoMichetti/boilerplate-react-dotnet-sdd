namespace Platform.IntegrationTests.Tenancy;

using Npgsql;
using Platform.Application.Tenancy;
using Platform.Domain.Tenancy;
using Platform.Infrastructure.Persistence.DesignTime;
using Platform.Infrastructure.Persistence.TenantAccess;
using Platform.IntegrationTests.Fixtures;
using Platform.IntegrationTests.Support;
using Xunit;

/// <summary>
/// T254 (data-model §10.4–§10.6, D43): primeira migration incremental <c>PermissoesAgendadorSessoes</c> em
/// banco novo, na atualização de um banco da versão publicada (v1) com dados sintéticos, com e sem o grupo do
/// agendador, e o reconhecimento da cadeia parcial pelo tooling e pela readiness. Cada cenário usa bancos
/// próprios da fixture, então a ordem dos testes não importa.
/// </summary>
public sealed class TestesMigracaoIncrementalAgendador(FixtureInstalacaoPostgres fixture)
    : IClassFixture<FixtureInstalacaoPostgres>
{
    private const string SufixoInicial = "_EsquemaInicialAcessoTenant";
    private const string SufixoIncremental = "_PermissoesAgendadorSessoes";
    private const long OperacoesSemeadas = 10;

    /// <summary>Privilégios do grupo do agendador depois da v2: exatamente os de data-model §10.4.</summary>
    private static readonly string[] PrivilegiosAgendador =
    [
        "access.operacoes_acesso:INSERT",
        "access.sessoes_autenticacao:DELETE",
        "access.sessoes_autenticacao:SELECT",
        "foundation.__EFMigrationsHistory:SELECT",
        "foundation.identidade_banco:SELECT",
        "schema.access:USAGE",
        "schema.foundation:USAGE",
    ];

    /// <summary>Só o que o passo privilegiado concede (sem privilégio de tabela).</summary>
    private static readonly string[] PrivilegiosSoDoPassoPrivilegiado = ["schema.access:USAGE", "schema.foundation:USAGE"];

    private static readonly string[] TiposOperacao =
    [
        "CriarConta", "DesativarConta", "ReativarConta", "RedefinirSenha", "RevogarSessoes",
        "ConcederPermissao", "RevogarPermissao", "LimparSessoes", "RevogarTodasSessoes", "RevisarAcesso",
    ];

    private static readonly DateTimeOffset Agora = new(2026, 12, 8, 12, 0, 0, TimeSpan.Zero);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public void Cadeia_TemAInicialCongeladaSeguidaDaIncremental()
    {
        (string inicial, string incremental) = Cadeia();

        Assert.EndsWith(SufixoInicial, inicial, StringComparison.Ordinal);
        Assert.EndsWith(SufixoIncremental, incremental, StringComparison.Ordinal);
    }

    [Fact]
    public async Task BancoNovo_AplicaACadeiaCompletaEReaplicaSemEfeito()
    {
        (string inicial, string incremental) = Cadeia();
        InstalacaoTestePostgres nova = await fixture.CriarInstalacaoAsync("nova", comAgendador: true, Token);

        await BancoTeste.MigrarAsync(nova, tokenCancelamento: Token);

        Assert.Equal(new[] { inicial, incremental }, await LerHistoricoAsync(nova));
        await AssertColunaPapelExecutorAsync(nova);
        Assert.Equal(Ordenar(PrivilegiosAgendador), await LerPrivilegiosAsync(nova, nova.PapelAgendador));
        IReadOnlyList<string> runtime = await LerPrivilegiosAsync(nova, nova.PapelExecucao);
        IReadOnlyList<string> operador = await LerPrivilegiosAsync(nova, nova.PapelOperador);

        await BancoTeste.MigrarAsync(nova, tokenCancelamento: Token);

        Assert.Equal(new[] { inicial, incremental }, await LerHistoricoAsync(nova));
        Assert.Equal(Ordenar(PrivilegiosAgendador), await LerPrivilegiosAsync(nova, nova.PapelAgendador));
        Assert.Equal(runtime, await LerPrivilegiosAsync(nova, nova.PapelExecucao));
        Assert.Equal(operador, await LerPrivilegiosAsync(nova, nova.PapelOperador));
    }

    [Fact]
    public async Task AtualizacaoDaVersaoPublicada_PreservaDadosEPrivilegiosDeAEDeixaBIntacto()
    {
        (string inicial, string incremental) = Cadeia();
        InstalacaoTestePostgres a = await fixture.CriarInstalacaoAsync("upa", comAgendador: false, Token);
        InstalacaoTestePostgres b = await fixture.CriarInstalacaoAsync("upb", comAgendador: false, Token);
        foreach (InstalacaoTestePostgres publicada in new[] { a, b })
        {
            await BancoTeste.MigrarAteAsync(publicada, inicial, tokenCancelamento: Token);
            await SemearDadosV1Async(publicada);
        }

        Dictionary<string, IReadOnlyList<string>> colunasA = await LerColunasAsync(a);
        Dictionary<string, IReadOnlyList<string>> colunasB = await LerColunasAsync(b);
        Dictionary<string, string> impressaoA = await ImprimirAsync(a, colunasA);
        Dictionary<string, string> impressaoB = await ImprimirAsync(b, colunasB);
        IReadOnlyList<string> runtimeA = await LerPrivilegiosAsync(a, a.PapelExecucao);
        IReadOnlyList<string> operadorA = await LerPrivilegiosAsync(a, a.PapelOperador);

        // O tooling da v2 aceita o banco da v1 (prefixo da cadeia) mesmo sem autorização de banco vazio.
        await PreflightMigracaoTenant.ExecutarPreflightAsync(Opcoes(a), AcessoTenantDbContextFactory.CadeiaConhecida(), Token);

        await fixture.PrepararAgendadorAsync(a, Token);
        await BancoTeste.MigrarAsync(a, tokenCancelamento: Token);

        Assert.Equal(new[] { inicial, incremental }, await LerHistoricoAsync(a));
        Assert.Equal(impressaoA, await ImprimirAsync(a, colunasA));
        await AssertColunaPapelExecutorAsync(a);
        Assert.Equal(
            (OperacoesSemeadas, OperacoesSemeadas),
            await ContarPapelExecutorOperadorAsync(a));
        Assert.Equal(runtimeA, await LerPrivilegiosAsync(a, a.PapelExecucao));
        Assert.Equal(operadorA, await LerPrivilegiosAsync(a, a.PapelOperador));
        Assert.Equal(Ordenar(PrivilegiosAgendador), await LerPrivilegiosAsync(a, a.PapelAgendador));

        // B não foi tocado pela atualização de A.
        Assert.Equal(new[] { inicial }, await LerHistoricoAsync(b));
        Assert.Equal(impressaoB, await ImprimirAsync(b, colunasB));
        Assert.False(await ExisteColunaPapelExecutorAsync(b));

        // Em seguida, B também é atualizado.
        await fixture.PrepararAgendadorAsync(b, Token);
        await BancoTeste.MigrarAsync(b, tokenCancelamento: Token);

        Assert.Equal(new[] { inicial, incremental }, await LerHistoricoAsync(b));
        Assert.Equal(impressaoB, await ImprimirAsync(b, colunasB));
        Assert.Equal((OperacoesSemeadas, OperacoesSemeadas), await ContarPapelExecutorOperadorAsync(b));
        Assert.Equal(Ordenar(PrivilegiosAgendador), await LerPrivilegiosAsync(b, b.PapelAgendador));
    }

    [Fact]
    public async Task AtualizacaoSemOGrupoDoAgendador_FalhaEDeixaOBancoNaVersaoPublicada()
    {
        (string inicial, _) = Cadeia();
        InstalacaoTestePostgres a = await fixture.CriarInstalacaoAsync("semg", comAgendador: false, Token);
        await BancoTeste.MigrarAteAsync(a, inicial, tokenCancelamento: Token);
        await SemearDadosV1Async(a);
        Dictionary<string, IReadOnlyList<string>> colunas = await LerColunasAsync(a);
        Dictionary<string, string> impressao = await ImprimirAsync(a, colunas);

        PostgresException falha = await Assert.ThrowsAsync<PostgresException>(
            () => BancoTeste.MigrarAsync(a, tokenCancelamento: Token));

        Assert.Contains(a.PapelAgendador, falha.MessageText, StringComparison.Ordinal);
        Assert.Contains("passo privilegiado", falha.MessageText, StringComparison.Ordinal);
        Assert.Equal(new[] { inicial }, await LerHistoricoAsync(a));
        Assert.False(await ExisteColunaPapelExecutorAsync(a));
        Assert.Equal(impressao, await ImprimirAsync(a, colunas));
    }

    [Fact]
    public async Task VersaoAtual_RecusaNaReadinessBancoSoComAInicialEAceitaNoTooling()
    {
        (string inicial, _) = Cadeia();
        InstalacaoTestePostgres publicada = await fixture.CriarInstalacaoAsync("prnt", comAgendador: true, Token);
        await BancoTeste.MigrarAteAsync(publicada, inicial, tokenCancelamento: Token);

        await using AcessoTenantDbContext contextoRuntime = BancoTeste.CriarContexto(publicada.StringConexaoExecucao);
        IdentidadeBancoTenantSnapshot snapshot = await new VerificadorIdentidadeBancoTenant(contextoRuntime).LerAsync(Token);

        Assert.Equal(publicada.IdTenant, snapshot.IdTenant);
        Assert.False(snapshot.PossuiVersaoMigracaoEsperada);
        await PreflightMigracaoTenant.ExecutarPreflightAsync(Opcoes(publicada), AcessoTenantDbContextFactory.CadeiaConhecida(), Token);
    }

    [Fact]
    public void VersaoPublicada_RecusaHistoricoComAIncremental()
    {
        // A v1 só conhece a inicial: um banco já atualizado para a v2 tem uma migration desconhecida para ela.
        (string inicial, string incremental) = Cadeia();

        InvalidOperationException recusa = Assert.Throws<InvalidOperationException>(
            () => PreflightMigracaoTenant.ValidarHistoricoComoPrefixo([inicial, incremental], [inicial]));

        Assert.Contains("desconhecidos", recusa.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Down_RemoveColunaCheckEPrivilegiosDeTabelaDoAgendador()
    {
        // O Down existe por exigência do EF; não é meio de recuperação (FR-032), mas deve desfazer a incremental.
        (string inicial, _) = Cadeia();
        InstalacaoTestePostgres instalacao = await fixture.CriarInstalacaoAsync("down", comAgendador: true, Token);
        await BancoTeste.MigrarAsync(instalacao, tokenCancelamento: Token);

        await BancoTeste.MigrarAteAsync(instalacao, inicial, tokenCancelamento: Token);

        Assert.Equal(new[] { inicial }, await LerHistoricoAsync(instalacao));
        Assert.False(await ExisteColunaPapelExecutorAsync(instalacao));
        Assert.Equal(0L, await EscalarAdminAsync<long>(
            instalacao, "SELECT count(*) FROM pg_constraint WHERE conname = 'ck_operacoes_acesso_papel_executor'"));
        Assert.Equal(Ordenar(PrivilegiosSoDoPassoPrivilegiado), await LerPrivilegiosAsync(instalacao, instalacao.PapelAgendador));
    }

    /// <summary>
    /// IDs da inicial e da incremental. Falha com mensagem clara enquanto a incremental não existir.
    /// </summary>
    private static (string Inicial, string Incremental) Cadeia()
    {
        IReadOnlyList<string> cadeia = AcessoTenantDbContextFactory.CadeiaConhecida();
        Assert.True(
            cadeia.Count == 2 && cadeia[1].EndsWith(SufixoIncremental, StringComparison.Ordinal),
            $"Cadeia esperada: inicial + *{SufixoIncremental}; atual: {string.Join(", ", cadeia)}.");
        return (cadeia[0], cadeia[1]);
    }

    private static IReadOnlyList<string> Ordenar(IEnumerable<string> itens) => [.. itens.Order(StringComparer.Ordinal)];

    private static OpcoesPreflightMigracao Opcoes(InstalacaoTestePostgres instalacao) => new(
        CodigoAplicacao: "app-teste",
        IdAmbiente: instalacao.IdAmbiente,
        IdTenant: instalacao.IdTenant,
        EstadoTenant: EstadoTenant.Inativo,
        StringConexao: instalacao.StringConexaoProprietario,
        PermissaoInicializarBancoVazioBruta: "false",
        IdTenantCli: instalacao.IdTenant,
        IdAmbienteCli: instalacao.IdAmbiente);

    private static async Task<IReadOnlyList<string>> LerHistoricoAsync(InstalacaoTestePostgres instalacao)
    {
        List<string> ids = [];
        await using NpgsqlConnection conexao = new(instalacao.StringConexaoAdministrador);
        await conexao.OpenAsync(Token);
        await using NpgsqlCommand comando = new(
            "SELECT \"MigrationId\" FROM foundation.\"__EFMigrationsHistory\" ORDER BY \"MigrationId\"", conexao);
        await using NpgsqlDataReader leitor = await comando.ExecuteReaderAsync(Token);
        while (await leitor.ReadAsync(Token))
        {
            ids.Add(leitor.GetString(0));
        }

        return ids;
    }

    private static async Task<bool> ExisteColunaPapelExecutorAsync(InstalacaoTestePostgres instalacao) =>
        await EscalarAdminAsync<long>(
            instalacao,
            "SELECT count(*) FROM information_schema.columns " +
            "WHERE table_schema = 'access' AND table_name = 'operacoes_acesso' AND column_name = 'PapelExecutor'") == 1;

    /// <summary>Coluna da §10.3: <c>varchar(16)</c> não nula, sem valor padrão, com o CHECK do papel.</summary>
    private static async Task AssertColunaPapelExecutorAsync(InstalacaoTestePostgres instalacao)
    {
        Assert.Equal(
            "character varying|16|NO|",
            await EscalarAdminAsync<string>(
                instalacao,
                "SELECT data_type || '|' || character_maximum_length || '|' || is_nullable || '|' || coalesce(column_default, '') " +
                "FROM information_schema.columns " +
                "WHERE table_schema = 'access' AND table_name = 'operacoes_acesso' AND column_name = 'PapelExecutor'"));
        Assert.Equal(1L, await EscalarAdminAsync<long>(
            instalacao, "SELECT count(*) FROM pg_constraint WHERE conname = 'ck_operacoes_acesso_papel_executor' AND contype = 'c'"));
    }

    private static async Task<(long Operador, long Total)> ContarPapelExecutorOperadorAsync(InstalacaoTestePostgres instalacao)
    {
        await using NpgsqlConnection conexao = new(instalacao.StringConexaoAdministrador);
        await conexao.OpenAsync(Token);
        await using NpgsqlCommand comando = new(
            "SELECT count(*) FILTER (WHERE \"PapelExecutor\" = 'Operador'), count(*) FROM access.operacoes_acesso", conexao);
        await using NpgsqlDataReader leitor = await comando.ExecuteReaderAsync(Token);
        Assert.True(await leitor.ReadAsync(Token));
        return (leitor.GetInt64(0), leitor.GetInt64(1));
    }

    /// <summary>
    /// Privilégios efetivos do papel (diretos, herdados e de PUBLIC) nos esquemas da aplicação: por tabela,
    /// por sequência e nos esquemas. Comparar o conjunto inteiro garante “exatamente” e não só “pelo menos”.
    /// </summary>
    private static async Task<IReadOnlyList<string>> LerPrivilegiosAsync(InstalacaoTestePostgres instalacao, string papel)
    {
        const string Sql = """
            SELECT item FROM (
                SELECT n.nspname || '.' || c.relname || ':' || p AS item
                FROM pg_class c JOIN pg_namespace n ON n.oid = c.relnamespace
                CROSS JOIN unnest(ARRAY['SELECT', 'INSERT', 'UPDATE', 'REFERENCES']) AS p
                WHERE n.nspname IN ('foundation', 'access') AND c.relkind IN ('r', 'p', 'v', 'm', 'f')
                  AND has_any_column_privilege(@papel::name, c.oid, p)
                UNION ALL
                SELECT n.nspname || '.' || c.relname || ':' || p
                FROM pg_class c JOIN pg_namespace n ON n.oid = c.relnamespace
                CROSS JOIN unnest(ARRAY['DELETE', 'TRUNCATE', 'TRIGGER']) AS p
                WHERE n.nspname IN ('foundation', 'access') AND c.relkind IN ('r', 'p', 'v', 'm', 'f')
                  AND has_table_privilege(@papel::name, c.oid, p)
                UNION ALL
                SELECT n.nspname || '.' || c.relname || ':' || p
                FROM pg_class c JOIN pg_namespace n ON n.oid = c.relnamespace
                CROSS JOIN unnest(ARRAY['USAGE', 'SELECT', 'UPDATE']) AS p
                WHERE n.nspname IN ('foundation', 'access') AND c.relkind = 'S'
                  AND has_sequence_privilege(@papel::name, c.oid, p)
                UNION ALL
                SELECT 'schema.' || s || ':' || p
                FROM unnest(ARRAY['foundation', 'access']) AS s CROSS JOIN unnest(ARRAY['USAGE', 'CREATE']) AS p
                WHERE has_schema_privilege(@papel::name, s, p)
            ) privilegios
            """;
        List<string> itens = [];
        await using NpgsqlConnection conexao = new(instalacao.StringConexaoAdministrador);
        await conexao.OpenAsync(Token);
        await using NpgsqlCommand comando = new(Sql, conexao);
        comando.Parameters.AddWithValue("papel", papel);
        await using NpgsqlDataReader leitor = await comando.ExecuteReaderAsync(Token);
        while (await leitor.ReadAsync(Token))
        {
            itens.Add(leitor.GetString(0));
        }

        return Ordenar(itens);
    }

    /// <summary>Colunas de cada tabela da aplicação na versão publicada, para imprimir os mesmos dados depois.</summary>
    private static async Task<Dictionary<string, IReadOnlyList<string>>> LerColunasAsync(InstalacaoTestePostgres instalacao)
    {
        Dictionary<string, List<string>> colunas = new(StringComparer.Ordinal);
        await using NpgsqlConnection conexao = new(instalacao.StringConexaoAdministrador);
        await conexao.OpenAsync(Token);
        await using NpgsqlCommand comando = new(
            "SELECT table_schema || '.' || table_name, column_name FROM information_schema.columns " +
            "WHERE table_schema IN ('foundation', 'access') AND table_name <> '__EFMigrationsHistory' " +
            "ORDER BY table_schema, table_name, ordinal_position",
            conexao);
        await using NpgsqlDataReader leitor = await comando.ExecuteReaderAsync(Token);
        while (await leitor.ReadAsync(Token))
        {
            string tabela = leitor.GetString(0);
            if (!colunas.TryGetValue(tabela, out List<string>? lista))
            {
                lista = [];
                colunas[tabela] = lista;
            }

            lista.Add(leitor.GetString(1));
        }

        Assert.Equal(8, colunas.Count);
        return colunas.ToDictionary(par => par.Key, par => (IReadOnlyList<string>)par.Value, StringComparer.Ordinal);
    }

    /// <summary>Contagem e hash de todas as linhas de cada tabela, só com as colunas da versão publicada.</summary>
    private static async Task<Dictionary<string, string>> ImprimirAsync(
        InstalacaoTestePostgres instalacao, Dictionary<string, IReadOnlyList<string>> colunas)
    {
        Dictionary<string, string> impressao = new(StringComparer.Ordinal);
        await using NpgsqlConnection conexao = new(instalacao.StringConexaoAdministrador);
        await conexao.OpenAsync(Token);
        foreach ((string tabela, IReadOnlyList<string> nomes) in colunas)
        {
            string lista = string.Join(", ", nomes.Select(nome => $"\"{nome}\""));
            string[] partes = tabela.Split('.');
            await using NpgsqlCommand comando = new(
                $"SELECT count(*)::text || ':' || coalesce(md5(string_agg(linha, '|' ORDER BY linha)), '-') " +
                $"FROM (SELECT ROW({lista})::text AS linha FROM \"{partes[0]}\".\"{partes[1]}\") linhas",
                conexao);
            impressao[tabela] = (string)(await comando.ExecuteScalarAsync(Token))!;
        }

        return impressao;
    }

    /// <summary>
    /// Dados sintéticos da v1 escritos pelo owner: duas contas (uma desativada), concessões, uma sessão válida,
    /// uma revogada e um registro de operação de cada um dos dez tipos, com os três resultados.
    /// </summary>
    private static async Task SemearDadosV1Async(InstalacaoTestePostgres instalacao)
    {
        Guid contaUm = Guid.CreateVersion7(Agora);
        Guid contaDois = Guid.CreateVersion7(Agora.AddMilliseconds(1));
        await using NpgsqlConnection conexao = new(instalacao.StringConexaoProprietario);
        await conexao.OpenAsync(Token);

        const string ColunasConta =
            "\"IdUsuario\", \"FkIdTenant\", \"NomeExibicao\", \"EstaAtivo\", \"CriadoEm\", \"TipoAutorCriacao\", \"AutorCriacao\", " +
            "\"IdOperacaoCriacao\", \"AlteradoEm\", \"TipoAutorAlteracao\", \"AutorAlteracao\", \"IdOperacaoAlteracao\", " +
            "\"UserName\", \"NormalizedUserName\", \"Email\", \"NormalizedEmail\", \"EmailConfirmed\", \"PasswordHash\", " +
            "\"SecurityStamp\", \"ConcurrencyStamp\", \"PhoneNumberConfirmed\", \"TwoFactorEnabled\", \"LockoutEnabled\", \"AccessFailedCount\"";
        await ExecutarAsync(
            conexao,
            $"INSERT INTO access.usuarios ({ColunasConta}) VALUES " +
            "(@um, @tenant, 'Conta Sintetica Um', true, @agora, 'Operador', 'op', gen_random_uuid(), NULL, NULL, NULL, NULL, " +
            "'um@exemplo.invalido', 'UM@EXEMPLO.INVALIDO', 'um@exemplo.invalido', 'UM@EXEMPLO.INVALIDO', false, 'hash-um', 'carimbo-um', 'conc-um', false, false, true, 0), " +
            "(@dois, @tenant, 'Conta Sintetica Dois', false, @agora, 'Operador', 'op', gen_random_uuid(), @agora, 'Operador', 'op', gen_random_uuid(), " +
            "'dois@exemplo.invalido', 'DOIS@EXEMPLO.INVALIDO', 'dois@exemplo.invalido', 'DOIS@EXEMPLO.INVALIDO', false, 'hash-dois', 'carimbo-dois', 'conc-dois', false, false, true, 2)",
            (comando) =>
            {
                comando.Parameters.AddWithValue("um", contaUm);
                comando.Parameters.AddWithValue("dois", contaDois);
                comando.Parameters.AddWithValue("tenant", instalacao.IdTenant);
            });

        await ExecutarAsync(
            conexao,
            "INSERT INTO access.permissoes_usuario (\"FkIdUsuario\", \"CodigoPermissao\", \"CriadoEm\", \"TipoAutorCriacao\", \"AutorCriacao\", \"IdOperacaoCriacao\") VALUES " +
            "(@um, 'foundation.context.read', @agora, 'Operador', 'op', gen_random_uuid()), " +
            "(@dois, 'teste-sintetico.eco.ler', @agora, 'Operador', 'op', gen_random_uuid())",
            (comando) =>
            {
                comando.Parameters.AddWithValue("um", contaUm);
                comando.Parameters.AddWithValue("dois", contaDois);
            });

        await ExecutarAsync(
            conexao,
            "INSERT INTO access.sessoes_autenticacao (\"IdSessao\", \"FkIdUsuario\", \"EpocaAcesso\", \"TicketProtegido\", \"TetoAbsolutoEm\", " +
            "\"JanelaInatividadeMinutos\", \"UltimoUsoEm\", \"RevogadaEm\", \"Versao\", \"CriadoEm\", \"TipoAutorCriacao\", \"AutorCriacao\", " +
            "\"IdOperacaoCriacao\", \"AlteradoEm\", \"TipoAutorAlteracao\", \"AutorAlteracao\", \"IdOperacaoAlteracao\") VALUES " +
            "(gen_random_uuid(), @um, gen_random_uuid(), '\\x0102'::bytea, @agora + interval '480 minutes', 30, @agora, NULL, 1, @agora, 'Usuario', @um::text, gen_random_uuid(), NULL, NULL, NULL, NULL), " +
            "(gen_random_uuid(), @um, gen_random_uuid(), NULL, @agora + interval '480 minutes', 30, @agora, @agora, 2, @agora, 'Usuario', @um::text, gen_random_uuid(), @agora, 'Operador', 'op', gen_random_uuid())",
            (comando) => comando.Parameters.AddWithValue("um", contaUm));

        string[] resultados = ["Sucesso", "Negado", "Falha"];
        for (int i = 0; i < TiposOperacao.Length; i++)
        {
            string tipo = TiposOperacao[i];
            bool limpeza = tipo == "LimparSessoes";
            bool permissao = tipo is "ConcederPermissao" or "RevogarPermissao";
            bool conta = !limpeza && tipo is not ("RevogarTodasSessoes" or "RevisarAcesso");
            await ExecutarAsync(
                conexao,
                "INSERT INTO access.operacoes_acesso (\"IdOperacao\", \"IdTenant\", \"IdAmbiente\", \"IdUsuarioAlvo\", \"LoginOperador\", " +
                "\"TipoOperacao\", \"CodigoPermissao\", \"RegistradaEm\", \"Resultado\", \"CodigoResultado\", \"RetencaoDias\", \"InstanteCorte\", \"QuantidadeRemovida\") " +
                "VALUES (@id, @tenant, @ambiente, @alvo, @login, @tipo, @codigo, @registrada, @resultado, @codigoResultado, @retencao, @corte, @removida)",
                (comando) =>
                {
                    comando.Parameters.AddWithValue("id", Guid.CreateVersion7(Agora.AddSeconds(i)));
                    comando.Parameters.AddWithValue("tenant", instalacao.IdTenant);
                    comando.Parameters.AddWithValue("ambiente", instalacao.IdAmbiente);
                    comando.Parameters.AddWithValue("alvo", conta ? contaUm : (object)DBNull.Value);
                    comando.Parameters.AddWithValue("login", instalacao.LoginOperadorUm);
                    comando.Parameters.AddWithValue("tipo", tipo);
                    comando.Parameters.AddWithValue("codigo", permissao ? "foundation.context.read" : (object)DBNull.Value);
                    comando.Parameters.AddWithValue("registrada", Agora.AddSeconds(i));
                    comando.Parameters.AddWithValue("resultado", resultados[i % resultados.Length]);
                    comando.Parameters.AddWithValue("codigoResultado", resultados[i % resultados.Length].ToUpperInvariant());
                    comando.Parameters.AddWithValue("retencao", limpeza ? 30 : (object)DBNull.Value);
                    comando.Parameters.AddWithValue("corte", limpeza ? Agora.AddDays(-30) : (object)DBNull.Value);
                    comando.Parameters.AddWithValue("removida", limpeza ? 1 : (object)DBNull.Value);
                });
        }

        Assert.Equal(OperacoesSemeadas, TiposOperacao.LongLength);
    }

    private static async Task ExecutarAsync(NpgsqlConnection conexao, string sql, Action<NpgsqlCommand> parametros)
    {
        await using NpgsqlCommand comando = new(sql, conexao);
        comando.Parameters.AddWithValue("agora", Agora);
        parametros(comando);
        await comando.ExecuteNonQueryAsync(Token);
    }

    private static async Task<T> EscalarAdminAsync<T>(InstalacaoTestePostgres instalacao, string sql)
    {
        await using NpgsqlConnection conexao = new(instalacao.StringConexaoAdministrador);
        await conexao.OpenAsync(Token);
        await using NpgsqlCommand comando = new(sql, conexao);
        return (T)(await comando.ExecuteScalarAsync(Token))!;
    }
}
