using Microsoft.VisualStudio.TestTools.UnitTesting;
using ValidadorJornada.Core.Services;
using ValidadorJornada.Core.Models;
using System.Collections.Generic;
using System.IO;

namespace ValidadorJornada.Tests.Services
{
    [TestClass]
    public class JornadaValidatorTests
    {
        private JornadaValidator _validator = null!;
        private JornadaConfig _config = null!;
        private CodigoService _codigoService = null!;
        private string _testPath = null!;

        [TestInitialize]
        public void Setup()
        {
            _config = new JornadaConfig
            {
                PeriodoMaximoHoras = 10.0,
                InterjornadaMinimaMinutos = 660,
                PeriodoMaximoSemIntervaloMinutos = 240,
                Jornadas = new List<Jornada>
                {
                    new Jornada
                    {
                        DuracaoMinutos = 240,
                        Nome = "Jornada Parcial 04:00",
                        HorasSemanais = 24,
                        HorasMensais = 120,
                        IntervaloMin = 0,
                        IntervaloMax = 0
                    },
                    new Jornada
                    {
                        DuracaoMinutos = 350,
                        Nome = "Jornada Reduzida 05:50",
                        HorasSemanais = 35,
                        HorasMensais = 175,
                        IntervaloMin = 15,
                        IntervaloMax = 120
                    },
                    new Jornada
                    {
                        DuracaoMinutos = 440,
                        Nome = "Jornada de 07:20",
                        HorasSemanais = 44,
                        HorasMensais = 220,
                        IntervaloMin = 60,
                        IntervaloMax = 120
                    },
                    new Jornada
                    {
                        DuracaoMinutos = 480,
                        Nome = "Jornada de 08:00",
                        HorasSemanais = 44,
                        HorasMensais = 220,
                        IntervaloMin = 60,
                        IntervaloMax = 120
                    }
                }
            };

            _testPath = Directory.CreateTempSubdirectory("ValidadorJornadaManual_").FullName;
            _codigoService = new CodigoService(_testPath);
            _validator = new JornadaValidator(_config, _codigoService);
        }

        [TestCleanup]
        public void Cleanup()
        {
            _codigoService?.Dispose();
            if (Directory.Exists(_testPath))
                Directory.Delete(_testPath, recursive: true);
        }

        [TestMethod]
        public void Validar_JornadaSimples_4Horas_Valido()
        {
            var horarios = "08:00 12:00";
            var resultado = _validator.Validar(horarios);
            Assert.IsTrue(resultado.Valido);
            Assert.AreEqual("04:00", resultado.DuracaoCalculada);
            Assert.AreEqual(24, resultado.HorasSemanais);
        }

        [TestMethod]
        public void Validar_JornadaComIntervalo_8Horas_Valido()
        {
            var horarios = "08:00 12:00 13:00 17:00";
            var resultado = _validator.Validar(horarios);
            Assert.IsTrue(resultado.Valido);
            Assert.AreEqual("08:00", resultado.DuracaoCalculada);
            Assert.AreEqual(44, resultado.HorasSemanais);
            Assert.IsNotNull(resultado.Intervalo);
        }

        [TestMethod]
        public void Validar_HorarioInvalido_RetornaErro()
        {
            var horarios = "25:00 30:00";
            var resultado = _validator.Validar(horarios);
            Assert.IsFalse(resultado.Valido);
            Assert.IsTrue(resultado.Mensagem.Contains("Formato inválido"));
        }

        [TestMethod]
        public void Validar_OrdemIncorreta_RetornaErro()
        {
            var horarios = "12:00 08:00";
            var resultado = _validator.Validar(horarios);
            Assert.IsFalse(resultado.Valido);
            Assert.IsTrue(resultado.Mensagem.Contains("antes do final"));
        }

        [TestMethod]
        public void Validar_IntervaloInsuficiente_RetornaErro()
        {
            var horarios = "08:00 12:00 12:50 16:50";
            var resultado = _validator.Validar(horarios);
            Assert.IsFalse(resultado.Valido);
            Assert.IsTrue(resultado.Mensagem.Contains("Intervalo insuficiente"));
        }

        [TestMethod]
        public void Validar_IntervaloExcessivo_RetornaErro()
        {
            var horarios = "08:00 12:00 14:01 18:01";
            var resultado = _validator.Validar(horarios);
            Assert.IsFalse(resultado.Valido);
        }

        [TestMethod]
        public void Validar_DuracaoExcede10Horas_RetornaErro()
        {
            var horarios = "08:00 19:00";
            var resultado = _validator.Validar(horarios);
            Assert.IsFalse(resultado.Valido);
            Assert.IsTrue(resultado.Mensagem.Contains("excede limite"));
        }

        [TestMethod]
        public void ValidarComInterjornada_11Horas_Valido()
        {
            var jornada1 = "08:00 12:00 13:00 17:00";
            var jornada2 = "04:00 08:00 09:00 13:00";

            var (resultado1, resultado2, msgInterjornada) = _validator.ValidarComInterjornada(jornada1, jornada2);

            Assert.IsTrue(resultado1.Valido);
            Assert.IsTrue(resultado2.Valido);
            StringAssert.StartsWith(msgInterjornada, "✅ Interjornada");
        }

        [TestMethod]
        public void ValidarComInterjornada_MenosDe11Horas_Invalido()
        {
            var jornada1 = "08:00 12:00 13:00 17:00";
            var jornada2 = "03:59 07:59";

            var (resultado1, resultado2, msgInterjornada) = _validator.ValidarComInterjornada(jornada1, jornada2);

            Assert.IsTrue(resultado1.Valido);
            Assert.IsTrue(resultado2.Valido);
            StringAssert.StartsWith(msgInterjornada, "❌ Interjornada insuficiente");
        }

        [TestMethod]
        public void ValidarModoSabado_8HMais4H_Valido()
        {
            var jornadaPrincipal = "08:00 12:00 13:00 17:00";
            var jornadaSabado = "08:00 12:00";

            var (resultado1, resultado2, msgInterjornada) = _validator.ValidarComInterjornada(
                jornadaPrincipal, jornadaSabado, isModoSabado: true);

            Assert.IsTrue(resultado1.Valido);
            Assert.IsTrue(resultado2.Valido);
            Assert.AreEqual("08:00", resultado1.DuracaoCalculada);
            Assert.AreEqual("04:00", resultado2.DuracaoCalculada);
            Assert.AreEqual(44, resultado2.HorasSemanais);
            Assert.AreEqual(220, resultado2.HorasMensais);
            StringAssert.Contains(msgInterjornada, "44h semanais");
        }

        [TestMethod]
        public void ValidarModoSabado_JornadaPrincipalNao8H_Invalido()
        {
            var jornadaPrincipal = "08:00 12:00";
            var jornadaSabado = "08:00 12:00";

            var (resultado1, resultado2, msgInterjornada) = _validator.ValidarComInterjornada(
                jornadaPrincipal, jornadaSabado, isModoSabado: true);

            Assert.IsTrue(resultado1.Valido);
            Assert.IsFalse(resultado2.Valido);
            Assert.IsTrue(resultado2.Mensagem.Contains("deve ser 8h"));
        }

        [TestMethod]
        public void Validar_CampoVazio_RetornaErro()
        {
            var horarios = "";
            var resultado = _validator.Validar(horarios);
            Assert.IsFalse(resultado.Valido);
            Assert.IsTrue(resultado.Mensagem.Contains("Digite os horários"));
        }

        [TestMethod]
        public void Validar_QuantidadeHorariosIncorreta_RetornaErro()
        {
            var horarios = "08:00 12:00 17:00";
            var resultado = _validator.Validar(horarios);
            Assert.IsFalse(resultado.Valido);
            Assert.IsTrue(resultado.Mensagem.Contains("Digite 2 ou 4 horários"));
        }

        [TestMethod]
        public void Validar_JornadaNaoCadastrada_RetornaErro()
        {
            var horarios = "08:00 14:00";
            var resultado = _validator.Validar(horarios);
            Assert.IsFalse(resultado.Valido);
            Assert.IsTrue(resultado.Mensagem.Contains("não é válida"));
        }

        [TestMethod]
        public void Validar_PrimeiroPeriodoExcede4Horas_RetornaErro()
        {
            var horarios = "08:00 13:00 14:00 17:00";
            var resultado = _validator.Validar(horarios);
            Assert.IsFalse(resultado.Valido);
            Assert.IsTrue(resultado.Mensagem.Contains("Primeiro período"));
        }
    }
}
