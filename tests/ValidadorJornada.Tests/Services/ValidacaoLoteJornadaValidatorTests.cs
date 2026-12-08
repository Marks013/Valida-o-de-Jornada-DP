using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ValidadorJornada.Core.Models;
using ValidadorJornada.Core.Services;

namespace ValidadorJornada.Tests.Services
{
    [TestClass]
    public class ValidacaoLoteJornadaValidatorTests
    {
        private ValidacaoLoteJornadaValidator _validator = null!;
        private CodigoService _codigoService = null!;
        private string _testPath = null!;

        [TestInitialize]
        public void Setup()
        {
            var config = new JornadaConfig
            {
                PeriodoMaximoHoras = 10,
                PeriodoMaximoSemIntervaloMinutos = 240,
                Jornadas =
                {
                    new Jornada { DuracaoMinutos = 240, Nome = "Jornada Parcial 04:00", IntervaloMin = 0, IntervaloMax = 0 },
                    new Jornada { DuracaoMinutos = 350, Nome = "Jornada Reduzida 05:50", IntervaloMin = 15, IntervaloMax = 120 },
                    new Jornada { DuracaoMinutos = 440, Nome = "Jornada de 07:20", IntervaloMin = 60, IntervaloMax = 120 },
                    new Jornada { DuracaoMinutos = 480, Nome = "Jornada de 08:00", IntervaloMin = 60, IntervaloMax = 120 }
                }
            };

            _testPath = Directory.CreateTempSubdirectory("ValidadorJornadaLote_").FullName;
            _codigoService = new CodigoService(_testPath);
            _validator = new ValidacaoLoteJornadaValidator(config, _codigoService);
            _validator.ConfigurarValidacao(new ValidacaoLoteConfig());
        }

        [TestCleanup]
        public void Cleanup()
        {
            _codigoService?.Dispose();
            if (Directory.Exists(_testPath))
                Directory.Delete(_testPath, recursive: true);
        }

        [TestMethod]
        public void ValidarHorariosArray_SabadoDeJornadaOitoHoras_AceitaQuatroHoras()
        {
            var resultado = _validator.ValidarHorariosArray(
                new[] { "08:00", "12:00" },
                linhaSabado: true,
                jornadaReferenciaMinutos: 480);

            Assert.IsTrue(resultado.Valido);
            Assert.AreEqual("04:00", resultado.DuracaoCalculada);
        }

        [TestMethod]
        public void ValidarHorariosArray_SabadoDeJornadaOitoHoras_RejeitaOitoHoras()
        {
            var resultado = _validator.ValidarHorariosArray(
                new[] { "08:00", "12:00", "14:00", "18:00" },
                linhaSabado: true,
                jornadaReferenciaMinutos: 480);

            Assert.IsFalse(resultado.Valido);
            StringAssert.Contains(resultado.Mensagem, "Sábado deve ter jornada de 04:00");
        }

        [TestMethod]
        public void ValidarHorariosArray_SabadoDeJornadaSeteEVinte_AceitaMesmaDuracao()
        {
            var resultado = _validator.ValidarHorariosArray(
                new[] { "07:30", "11:30", "13:30", "16:50" },
                linhaSabado: true,
                jornadaReferenciaMinutos: 440);

            Assert.IsTrue(resultado.Valido);
            Assert.AreEqual("07:20", resultado.DuracaoCalculada);
        }

        [TestMethod]
        public void ValidarHorariosArray_SabadoDeJornadaSeteEVinte_RejeitaQuatroHoras()
        {
            var resultado = _validator.ValidarHorariosArray(
                new[] { "08:00", "12:00" },
                linhaSabado: true,
                jornadaReferenciaMinutos: 440);

            Assert.IsFalse(resultado.Valido);
            StringAssert.Contains(resultado.Mensagem, "Sábado deve ter jornada de 07:20");
        }
    }
}
