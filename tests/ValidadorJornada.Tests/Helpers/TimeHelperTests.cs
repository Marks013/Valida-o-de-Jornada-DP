using Microsoft.VisualStudio.TestTools.UnitTesting;
using ValidadorJornada.Core.Helpers;
using System;

namespace ValidadorJornada.Tests.Helpers
{
    [TestClass]
    public class TimeHelperTests
    {
        [TestMethod]
        public void TryParseHorario_FormatoValido_RetornaTrue()
        {
            // Arrange
            var horario = "08:30";

            // Act
            var resultado = TimeHelper.TryParseHorario(horario, out var time);

            // Assert
            Assert.IsTrue(resultado);
            Assert.AreEqual(new TimeSpan(8, 30, 0), time);
        }

        [TestMethod]
        public void TryParseHorario_FormatoInvalido_RetornaFalse()
        {
            // Arrange
            var horario = "25:00";

            // Act
            var resultado = TimeHelper.TryParseHorario(horario, out var time);

            // Assert
            Assert.IsFalse(resultado);
            Assert.AreEqual(TimeSpan.Zero, time);
        }

        [TestMethod]
        public void FormatarDuracao_120Minutos_Retorna0200()
        {
            // Arrange
            var minutos = 120;

            // Act
            var resultado = TimeHelper.FormatarDuracao(minutos);

            // Assert
            Assert.AreEqual("02:00", resultado);
        }

        [TestMethod]
        public void FormatarTempoLegivel_90Minutos_Retorna1h30()
        {
            // Arrange
            var minutos = 90;

            // Act
            var resultado = TimeHelper.FormatarTempoLegivel(minutos);

            // Assert
            Assert.AreEqual("1h30", resultado);
        }

        [TestMethod]
        public void CalcularDuracaoMinutos_8as12_Retorna240()
        {
            // Arrange
            var inicio = new TimeSpan(8, 0, 0);
            var fim = new TimeSpan(12, 0, 0);

            // Act
            var resultado = TimeHelper.CalcularDuracaoMinutos(inicio, fim);

            // Assert
            Assert.AreEqual(240, resultado);
        }

        [TestMethod]
        public void ValidarOrdemCrescente_OrdemCorreta_RetornaTrue()
        {
            // Arrange
            var horarios = new[] 
            { 
                new TimeSpan(8, 0, 0),
                new TimeSpan(12, 0, 0),
                new TimeSpan(13, 0, 0),
                new TimeSpan(17, 0, 0)
            };

            // Act
            var resultado = TimeHelper.ValidarOrdemCrescente(horarios);

            // Assert
            Assert.IsTrue(resultado);
        }

        [TestMethod]
        public void ValidarOrdemCrescente_OrdemIncorreta_RetornaFalse()
        {
            // Arrange
            var horarios = new[] 
            { 
                new TimeSpan(12, 0, 0),
                new TimeSpan(8, 0, 0)
            };

            // Act
            var resultado = TimeHelper.ValidarOrdemCrescente(horarios);

            // Assert
            Assert.IsFalse(resultado);
        }

        [TestMethod]
        public void ValidarHorarioComercial_10h_RetornaTrue()
        {
            // Arrange
            var horario = new TimeSpan(10, 0, 0);

            // Act
            var resultado = TimeHelper.ValidarHorarioComercial(horario);

            // Assert
            Assert.IsTrue(resultado);
        }

        [TestMethod]
        public void ValidarHorarioComercial_23h_RetornaFalse()
        {
            // Arrange
            var horario = new TimeSpan(23, 0, 0);

            // Act
            var resultado = TimeHelper.ValidarHorarioComercial(horario);

            // Assert
            Assert.IsFalse(resultado);
        }

        [TestMethod]
        public void IsHorarioNoturno_23h_RetornaTrue()
        {
            // Arrange
            var horario = new TimeSpan(23, 0, 0);

            // Act
            var resultado = TimeHelper.IsHorarioNoturno(horario);

            // Assert
            Assert.IsTrue(resultado);
        }

        [TestMethod]
        public void IsHorarioNoturno_10h_RetornaFalse()
        {
            // Arrange
            var horario = new TimeSpan(10, 0, 0);

            // Act
            var resultado = TimeHelper.IsHorarioNoturno(horario);

            // Assert
            Assert.IsFalse(resultado);
        }

        [TestMethod]
        public void CalcularInterjornada_17as06_Retorna780Minutos()
        {
            // Arrange
            var fimJornada1 = new TimeSpan(17, 0, 0);
            var inicioJornada2 = new TimeSpan(6, 0, 0); // Próximo dia

            // Act
            var resultado = TimeHelper.CalcularInterjornada(fimJornada1, inicioJornada2);

            // Assert
            Assert.AreEqual(780, resultado); // 13 horas
        }

        [TestMethod]
        public void CalcularInterjornada_ViradaDeDia_CalculoCorreto()
        {
            // Arrange
            var fimJornada1 = new TimeSpan(22, 0, 0);
            var inicioJornada2 = new TimeSpan(7, 0, 0); // Próximo dia

            // Act
            var resultado = TimeHelper.CalcularInterjornada(fimJornada1, inicioJornada2);

            // Assert
            Assert.AreEqual(540, resultado); // 9 horas
        }

        [TestMethod]
        public void ValidarInterjornada_11Horas_RetornaTrue()
        {
            // Arrange
            var intervaloMinutos = 660; // 11 horas

            // Act
            var resultado = TimeHelper.ValidarInterjornada(intervaloMinutos);

            // Assert
            Assert.IsTrue(resultado);
        }

        [TestMethod]
        public void ValidarInterjornada_10Horas_RetornaFalse()
        {
            // Arrange
            var intervaloMinutos = 600; // 10 horas

            // Act
            var resultado = TimeHelper.ValidarInterjornada(intervaloMinutos);

            // Assert
            Assert.IsFalse(resultado);
        }

        [TestMethod]
        public void ExtrairPrimeiroHorario_ListaHorarios_RetornaPrimeiro()
        {
            // Arrange
            var horarios = "08:00 12:00 13:00 17:00";

            // Act
            var resultado = TimeHelper.ExtrairPrimeiroHorario(horarios);

            // Assert
            Assert.AreEqual(new TimeSpan(8, 0, 0), resultado);
        }

        [TestMethod]
        public void ExtrairUltimoHorario_ListaHorarios_RetornaUltimo()
        {
            // Arrange
            var horarios = "08:00 12:00 13:00 17:00";

            // Act
            var resultado = TimeHelper.ExtrairUltimoHorario(horarios);

            // Assert
            Assert.AreEqual(new TimeSpan(17, 0, 0), resultado);
        }

        [TestMethod]
        public void ValidarLimiteDiario_10Horas_RetornaTrue()
        {
            // Arrange
            var duracaoMinutos = 600; // 10 horas

            // Act
            var resultado = TimeHelper.ValidarLimiteDiario(duracaoMinutos);

            // Assert
            Assert.IsTrue(resultado);
        }

        [TestMethod]
        public void ValidarLimiteDiario_11Horas_RetornaFalse()
        {
            // Arrange
            var duracaoMinutos = 660; // 11 horas

            // Act
            var resultado = TimeHelper.ValidarLimiteDiario(duracaoMinutos);

            // Assert
            Assert.IsFalse(resultado);
        }
    }
}