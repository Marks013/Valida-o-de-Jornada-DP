using Microsoft.VisualStudio.TestTools.UnitTesting;
using ValidadorJornada.Core.Services;
using ValidadorJornada.Core.Models;
using System;
using System.IO;
using System.Collections.Generic;
using System.Text.Json;

namespace ValidadorJornada.Tests.Services
{
    [TestClass]
    public class CodigoServiceTests
    {
        private CodigoService _codigoService = null!;
        private string _testPath = null!;

        [TestInitialize]
        public void Setup()
        {
            // ✅ FIX 3: Cada teste tem seu diretório isolado
            _testPath = Path.Combine(Path.GetTempPath(), $"ValidadorJornadaTest_{Guid.NewGuid()}");
            Directory.CreateDirectory(_testPath);
            
            _codigoService = new CodigoService(_testPath, skipHeaders: true);
            
            // ✅ FIX 3: Garante estado limpo no início de cada teste
            _codigoService.SetAtivo(false);
        }

        [TestCleanup]
        public void Cleanup()
        {
            _codigoService?.Dispose();
            
            if (Directory.Exists(_testPath))
            {
                try
                {
                    Directory.Delete(_testPath, true);
                }
                catch
                {
                    // Se falhar ao deletar, não é crítico para o teste
                }
            }
        }

        [TestMethod]
        public void BuscarCodigo_CodigoExistente_RetornaCodigo()
        {
            var horarios = "08:00 12:00 13:00 17:00";
            var codigo = "J001";
            _codigoService.SalvarCodigo(horarios, codigo);

            var resultado = _codigoService.BuscarCodigo(horarios);

            Assert.AreEqual(codigo, resultado);
        }

        [TestMethod]
        public void BuscarCodigo_CodigoInexistente_RetornaNull()
        {
            // ✅ FIX 3: Não depende de estado de testes anteriores
            var resultado = _codigoService.BuscarCodigo("08:00 17:00");

            Assert.IsNull(resultado);
        }

        [TestMethod]
        public void SalvarCodigo_NovoParHorarioCodigo_Adiciona()
        {
            var horarios = "08:00 12:00 13:00 17:00";
            var codigo = "J002";

            _codigoService.SalvarCodigo(horarios, codigo);
            var resultado = _codigoService.BuscarCodigo(horarios);

            Assert.AreEqual(codigo, resultado);
        }

        [TestMethod]
        public void RemoverCodigo_CodigoExistente_Remove()
        {
            var horarios = "08:00 12:00 13:00 17:00";
            var codigo = "J003";
            _codigoService.SalvarCodigo(horarios, codigo);

            _codigoService.RemoverCodigo(horarios);
            var resultado = _codigoService.BuscarCodigo(horarios);

            Assert.IsNull(resultado);
        }

        [TestMethod]
        public void SetAtivo_DesativarComCodigos_LimpaTodos()
        {
            _codigoService.SalvarCodigo("08:00 12:00", "J001");
            _codigoService.SalvarCodigo("08:00 17:00", "J002");

            _codigoService.SetAtivo(false);
            var total = _codigoService.ObterTotalCodigos();

            Assert.AreEqual(0, total);
            Assert.IsFalse(_codigoService.IsAtivo());
        }

        [TestMethod]
        public void ImportarCsv_ArquivoValido_ImportaCorretamente()
        {
            var csvPath = Path.Combine(_testPath, "codigos.csv");
            var csvContent = "Codigo,Horarios\nJ001,08:00 12:00 13:00 17:00\nJ002,08:00 17:00";
            File.WriteAllText(csvPath, csvContent);

            var resultado = _codigoService.ImportarArquivo(csvPath);

            Assert.IsTrue(resultado.Sucesso);
            Assert.AreEqual(2, resultado.TotalImportado);
            Assert.AreEqual("J001", _codigoService.BuscarCodigo("08:00 12:00 13:00 17:00"));
        }

        [TestMethod]
        public void ImportarJson_ArquivoValido_ImportaCorretamente()
        {
            var jsonPath = Path.Combine(_testPath, "codigos.json");
            var dados = new Dictionary<string, string>
            {
                { "08:00 12:00 13:00 17:00", "J001" },
                { "08:00 17:00", "J002" }
            };
            File.WriteAllText(jsonPath, JsonSerializer.Serialize(dados));

            var resultado = _codigoService.ImportarArquivo(jsonPath);

            Assert.IsTrue(resultado.Sucesso);
            Assert.AreEqual(2, resultado.TotalImportado);
        }

        [TestMethod]
        [ExpectedException(typeof(FileNotFoundException))]
        public void ImportarArquivo_ArquivoInexistente_LancaExcecao()
        {
            _codigoService.ImportarArquivo("arquivo_inexistente.xlsx");
        }

        [TestMethod]
        public void ObterTotalCodigos_ComVariosCodigos_RetornaQuantidadeCorreta()
        {
            // ✅ FIX 3: Setup já limpa, não precisa limpar novamente
            _codigoService.SalvarCodigo("08:00 12:00", "J001");
            _codigoService.SalvarCodigo("08:00 17:00", "J002");
            _codigoService.SalvarCodigo("09:00 18:00", "J003");

            var total = _codigoService.ObterTotalCodigos();

            Assert.AreEqual(3, total);
        }
    }

    [TestClass]
    public class ConfigServiceTests
    {
        private ConfigService _configService = null!;
        private string _testDirectory = null!;
        private string _baseDirectory = null!;
        private string _userDirectory = null!;
        private string _legacyConfigPath = null!;

        [TestInitialize]
        public void Setup()
        {
            _testDirectory = Directory.CreateTempSubdirectory("ValidadorJornadaRegras_").FullName;
            _baseDirectory = Path.Combine(_testDirectory, "instalacao");
            _userDirectory = Path.Combine(_testDirectory, "usuario");
            var resources = Directory.CreateDirectory(Path.Combine(_baseDirectory, "Resources"));
            File.Copy(
                Path.Combine(AppContext.BaseDirectory, "Resources", "config.json"),
                Path.Combine(resources.FullName, "config.json"));

            _legacyConfigPath = Path.Combine(_baseDirectory, "config.json");
            _configService = new ConfigService(_baseDirectory, _userDirectory);
        }

        [TestCleanup]
        public void Cleanup()
        {
            if (Directory.Exists(_testDirectory))
                Directory.Delete(_testDirectory, recursive: true);
        }

        [TestMethod]
        public void LoadConfig_ConfigValida_CarregaCorretamente()
        {
            GravarConfigLegada("Jornada Parcial 04:00");

            var config = _configService.LoadConfig();

            Assert.IsTrue(config.Jornadas.Count > 0);
            Assert.AreEqual(10.0, config.PeriodoMaximoHoras);
            Assert.AreEqual(660, config.InterjornadaMinimaMinutos);
        }

        [TestMethod]
        public void LoadConfig_SegundaChamada_UsaCache()
        {
            GravarConfigLegada("Jornada usada em cache");
            var primeiraLeitura = _configService.LoadConfig();
            File.Delete(_legacyConfigPath);

            Assert.AreSame(primeiraLeitura, _configService.LoadConfig());
        }

        [TestMethod]
        public void SaveConfig_NovaConfig_SalvaCorretamente()
        {
            GravarConfigLegada("Jornada Teste");
            var config = _configService.LoadConfig().CriarCopia();
            config.CacheHistoricoMinutos = 45;
            config.ValidarPeriodos = false;
            config.Jornadas[0].Ativa = false;
            config.Jornadas[0].IntervaloMin = 25;
            config.Jornadas[0].PeriodoMaximoSemIntervaloMinutos = 195;
            config.Jornadas[0].PeriodoMaximoTotalMinutos = 300;

            _configService.SaveConfig(config);
            var configRecarregada = new ConfigService(_baseDirectory, _userDirectory).LoadConfig();

            Assert.AreEqual(45, configRecarregada.CacheHistoricoMinutos);
            Assert.IsFalse(configRecarregada.ValidarPeriodos);
            Assert.IsFalse(configRecarregada.Jornadas[0].Ativa);
            Assert.AreEqual(25, configRecarregada.Jornadas[0].IntervaloMin);
            Assert.AreEqual(195, configRecarregada.Jornadas[0].PeriodoMaximoSemIntervaloMinutos);
            Assert.AreEqual(300, configRecarregada.Jornadas[0].PeriodoMaximoTotalMinutos);
            Assert.IsTrue(File.Exists(_legacyConfigPath));
        }

        [TestMethod]
        [ExpectedException(typeof(InvalidOperationException))]
        public void LoadConfig_JornadaSemNome_LancaExcecao()
        {
            GravarConfigLegada("");
            _configService.LoadConfig();
        }

        [TestMethod]
        [ExpectedException(typeof(InvalidOperationException))]
        public void LoadConfig_IntervaloMinimoMaiorQueMaximo_LancaExcecao()
        {
            GravarConfigLegada("Jornada Teste", intervaloMin: 120, intervaloMax: 60);
            _configService.LoadConfig();
        }

        [TestMethod]
        public void LoadConfig_LegadoIncluiJornadaNovaEPreservaPersonalizacao()
        {
            GravarConfigLegada("Jornada personalizada", intervaloMin: 15, intervaloMax: 35);

            var config = _configService.LoadConfig();

            var legada = config.Jornadas.Find(jornada => jornada.DuracaoMinutos == 240);
            Assert.IsNotNull(legada);
            Assert.IsTrue(legada.Ativa);
            Assert.AreEqual("Jornada personalizada", legada.Nome);
            Assert.AreEqual(15, legada.IntervaloMin);
            Assert.AreEqual(35, legada.IntervaloMax);

            var nova = config.Jornadas.Find(jornada => jornada.DuracaoMinutos == 504);
            Assert.IsNotNull(nova);
            Assert.IsTrue(nova.Ativa);
            Assert.AreEqual(42, nova.HorasSemanais);
        }

        [TestMethod]
        public void LoadConfig_ArquivoDoUsuarioCorrompido_UsaPadraoSemApagarArquivo()
        {
            Directory.CreateDirectory(_userDirectory);
            var caminho = Path.Combine(_userDirectory, "regras-jornadas.json");
            File.WriteAllText(caminho, "{");

            var config = _configService.LoadConfig();

            Assert.IsTrue(config.Jornadas.Exists(jornada => jornada.DuracaoMinutos == 504));
            Assert.IsNotNull(_configService.AvisoCarregamento);
            Assert.AreEqual("{", File.ReadAllText(caminho));
        }

        [TestMethod]
        public void SaveConfig_RegrasAtivasDuplicadas_PreservaConfiguracaoAnterior()
        {
            var config = _configService.LoadConfig().CriarCopia();
            _configService.SaveConfig(config);

            var invalida = config.CriarCopia();
            invalida.Jornadas.Add(new Jornada { DuracaoMinutos = 504, Nome = "Duração duplicada" });
            Assert.ThrowsException<InvalidOperationException>(() => _configService.SaveConfig(invalida));

            var configRecarregada = new ConfigService(_baseDirectory, _userDirectory).LoadConfig();
            Assert.AreEqual(config.Jornadas.Count, configRecarregada.Jornadas.Count);
        }

        private void GravarConfigLegada(string nome, int intervaloMin = 0, int intervaloMax = 0)
        {
            var config = new
            {
                jornadas = new[]
                {
                    new
                    {
                        duracaoMinutos = 240, nome, horasSemanais = 24, horasMensais = 120,
                        intervaloMin, intervaloMax, diasValidos = new[] { "util", "sabado" }
                    }
                },
                periodoMaximoHoras = 10.0,
                interjornadaMinimaMinutos = 660,
                periodoMaximoSemIntervaloMinutos = 240,
                cacheHistoricoMinutos = 30,
                skipHeadersOnImport = true
            };
            File.WriteAllText(_legacyConfigPath, JsonSerializer.Serialize(config));
        }
    }
}
