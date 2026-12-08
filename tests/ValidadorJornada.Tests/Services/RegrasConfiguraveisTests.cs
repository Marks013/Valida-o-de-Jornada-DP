using System;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ValidadorJornada.Core.Models;
using ValidadorJornada.Core.Services;

namespace ValidadorJornada.Tests.Services
{
    [TestClass]
    public class RegrasConfiguraveisTests
    {
        private const string InicioPadrao = "08:00 12:12 13:12 17:24";
        private JornadaConfig _config = null!;
        private CodigoService _codigos = null!;
        private string _testPath = null!;

        [TestInitialize]
        public void Setup()
        {
            _testPath = Directory.CreateTempSubdirectory("ValidadorJornadaRegras_").FullName;
            _config = new ConfigService(AppContext.BaseDirectory, _testPath).LoadDefaultConfig();
            _codigos = new CodigoService(_testPath);
        }

        [TestCleanup]
        public void Cleanup()
        {
            _codigos?.Dispose();
            if (Directory.Exists(_testPath))
                Directory.Delete(_testPath, recursive: true);
        }

        [DataTestMethod]
        [DataRow(InicioPadrao)] // Intervalo mínimo de 1h.
        [DataRow("07:50 11:44 13:00 17:30")] // Segundo período de 4h30.
        [DataRow("08:00 12:12 14:12 18:24")] // Intervalo máximo de 2h e janela total de 10h24.
        public void JornadaOitoEVinteQuatro_DentroDosLimites_ValidaNosDoisModos(string horarios)
        {
            var (manual, lote) = ValidarNosDoisModos(horarios);
            foreach (var resultado in new[] { manual, lote })
            {
                Assert.IsTrue(resultado.Valido, resultado.Mensagem);
                Assert.AreEqual("08:24", resultado.DuracaoCalculada);
                Assert.AreEqual(42, resultado.HorasSemanais);
                Assert.AreEqual(210, resultado.HorasMensais);
            }
        }

        [DataTestMethod]
        [DataRow("08:00 12:12 13:11 17:23")] // Intervalo de 59 minutos.
        [DataRow("08:00 12:12 14:13 18:25")] // Intervalo de 121 minutos.
        [DataRow("07:50 11:40 13:00 17:34")] // Segundo período de 4h34.
        [DataRow("08:00 12:12 13:12 17:25")] // Duração de 08:25.
        [DataRow("08:00 16:24")] // Dois horários sem intervalo.
        public void JornadaOitoEVinteQuatro_DescumpreRegra_RejeitaNosDoisModos(string horarios)
        {
            AfirmarValidade(horarios, esperado: false);
        }

        [TestMethod]
        public void JornadaInativa_NaoEReconhecidaNoManualNemNoLote()
        {
            _config.Jornadas.Single(jornada => jornada.DuracaoMinutos == 504).Ativa = false;

            AfirmarValidade(InicioPadrao, esperado: false);
            AfirmarValidade("08:00 12:00 13:00 17:00", esperado: true);
        }

        [TestMethod]
        public void Lote_NoSabado_RespeitaAConfiguracaoDaJornadaDeOitoEVinteQuatro()
        {
            var lote = new ValidacaoLoteJornadaValidator(_config, _codigos);
            var horarios = InicioPadrao.Split(' ');
            var resultado = lote.ValidarHorariosArray(horarios, linhaSabado: true, jornadaReferenciaMinutos: 504);
            Assert.IsFalse(resultado.Valido, resultado.Mensagem);

            _config.Jornadas.Single(jornada => jornada.DuracaoMinutos == 504).AceitaSabado = true;
            resultado = lote.ValidarHorariosArray(horarios, linhaSabado: true, jornadaReferenciaMinutos: 504);
            Assert.IsTrue(resultado.Valido, resultado.Mensagem);
        }

        [TestMethod]
        public void LimiteDePeriodo_AtivadoEDesativadoNosDoisModos()
        {
            const string horarios = "07:50 11:40 13:00 17:34";
            AfirmarValidade(horarios, esperado: false);

            _config.Jornadas.Single(jornada => jornada.DuracaoMinutos == 504)
                .PeriodoMaximoSemIntervaloMinutos = 274;
            AfirmarValidade(horarios, esperado: true);

            _config.Jornadas.Single(jornada => jornada.DuracaoMinutos == 504)
                .PeriodoMaximoSemIntervaloMinutos = 270;
            _config.ValidarPeriodos = false;
            AfirmarValidade(horarios, esperado: true);
        }

        [TestMethod]
        public void JanelaTotal_AtivadaEDesativadaNosDoisModos()
        {
            const string horarios = "08:00 12:12 14:12 18:24";
            _config.Jornadas.Single(jornada => jornada.DuracaoMinutos == 504)
                .PeriodoMaximoTotalMinutos = 623;
            AfirmarValidade(horarios, esperado: false);

            _config.ValidarPeriodoTotal = false;
            AfirmarValidade(horarios, esperado: true);
        }

        [TestMethod]
        public void IntervaloETrabalhoDiario_RespeitamOsLimitesAtivosNosDoisModos()
        {
            const string semIntervaloSuficiente = "08:00 12:12 13:11 17:23";
            AfirmarValidade(semIntervaloSuficiente, esperado: false);
            _config.ValidarIntervalos = false;
            AfirmarValidade(semIntervaloSuficiente, esperado: true);

            _config.LimiteDiarioMinutos = 503;
            AfirmarValidade(InicioPadrao, esperado: false);
            _config.ValidarLimiteDiario = false;
            AfirmarValidade(InicioPadrao, esperado: true);
        }

        [TestMethod]
        public void Interjornada_PodeSerDesativadaSemDeixarDeValidarHorarios()
        {
            const string jornadaSeguinte = "04:00 08:00";
            var validator = new JornadaValidator(_config, _codigos);
            var (primeira, segunda, mensagem) = validator.ValidarComInterjornada(InicioPadrao, jornadaSeguinte);
            Assert.IsTrue(primeira.Valido);
            Assert.IsTrue(segunda.Valido);
            StringAssert.Contains(mensagem, "insuficiente");

            _config.ValidarInterjornada = false;
            (primeira, segunda, mensagem) = validator.ValidarComInterjornada(InicioPadrao, jornadaSeguinte);
            Assert.IsTrue(primeira.Valido);
            Assert.IsTrue(segunda.Valido);
            Assert.AreEqual(string.Empty, mensagem);
        }

        private (ValidationResult Manual, ValidationResult Lote) ValidarNosDoisModos(string horarios)
        {
            var manual = new JornadaValidator(_config, _codigos);
            var lote = new ValidacaoLoteJornadaValidator(_config, _codigos);
            return (manual.Validar(horarios), lote.ValidarHorariosArray(horarios.Split(' ')));
        }

        private void AfirmarValidade(string horarios, bool esperado)
        {
            var (manual, lote) = ValidarNosDoisModos(horarios);
            Assert.AreEqual(esperado, manual.Valido, manual.Mensagem);
            Assert.AreEqual(esperado, lote.Valido, lote.Mensagem);
        }
    }
}
