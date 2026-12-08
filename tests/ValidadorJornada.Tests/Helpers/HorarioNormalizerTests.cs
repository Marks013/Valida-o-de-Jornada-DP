using Microsoft.VisualStudio.TestTools.UnitTesting;
using ValidadorJornada.Core.Helpers;

namespace ValidadorJornada.Tests.Helpers
{
    [TestClass]
    public class HorarioNormalizerTests
    {
        [TestMethod]
        public void Normalizar_EspacosExtras_RemoveEspacos()
        {
            // Arrange
            var horarios = "  08:00    12:00  ";

            // Act
            var resultado = HorarioNormalizer.Normalizar(horarios);

            // Assert
            Assert.AreEqual("08:00 12:00", resultado);
        }

        [TestMethod]
        public void Normalizar_Tabs_SubstituiPorEspacos()
        {
            // Arrange
            var horarios = "08:00\t12:00\t13:00\t17:00";

            // Act
            var resultado = HorarioNormalizer.Normalizar(horarios);

            // Assert
            Assert.AreEqual("08:00 12:00 13:00 17:00", resultado);
        }

        [TestMethod]
        public void Normalizar_Vazio_RetornaVazio()
        {
            // Arrange
            var horarios = "";

            // Act
            var resultado = HorarioNormalizer.Normalizar(horarios);

            // Assert
            Assert.AreEqual(string.Empty, resultado);
        }

        [TestMethod]
        public void NormalizarComValidacao_FormatoValido_RetornaTrue()
        {
            // Arrange
            var horarios = "08:00 12:00";

            // Act
            var (valido, normalizado) = HorarioNormalizer.NormalizarComValidacao(horarios);

            // Assert
            Assert.IsTrue(valido);
            Assert.AreEqual("08:00 12:00", normalizado);
        }

        [TestMethod]
        public void NormalizarComValidacao_FormatoInvalido_RetornaFalse()
        {
            // Arrange
            var horarios = "08:00 25:00"; // Hora inválida

            // Act
            var (valido, normalizado) = HorarioNormalizer.NormalizarComValidacao(horarios);

            // Assert
            Assert.IsFalse(valido);
            Assert.AreEqual("08:00 25:00", normalizado);
        }

        [TestMethod]
        public void SaoIguais_MesmoConteudo_RetornaTrue()
        {
            // Arrange
            var horarios1 = "  08:00   12:00  ";
            var horarios2 = "08:00\t12:00";

            // Act
            var resultado = HorarioNormalizer.SaoIguais(horarios1, horarios2);

            // Assert
            Assert.IsTrue(resultado);
        }

        [TestMethod]
        public void SaoIguais_ConteudoDiferente_RetornaFalse()
        {
            // Arrange
            var horarios1 = "08:00 12:00";
            var horarios2 = "08:00 13:00";

            // Act
            var resultado = HorarioNormalizer.SaoIguais(horarios1, horarios2);

            // Assert
            Assert.IsFalse(resultado);
        }

        [TestMethod]
        public void SaoIguais_OrdemDiferente_RetornaFalse()
        {
            // Arrange
            var horarios1 = "08:00 12:00 13:00 17:00";
            var horarios2 = "08:00 13:00 12:00 17:00";

            // Act
            var resultado = HorarioNormalizer.SaoIguais(horarios1, horarios2);

            // Assert
            Assert.IsFalse(resultado);
        }

        [TestMethod]
        public void SaoIguais_CasosVazios_RetornaTrue()
        {
            // Arrange
            var horarios1 = "";
            var horarios2 = "   ";

            // Act
            var resultado = HorarioNormalizer.SaoIguais(horarios1, horarios2);

            // Assert
            Assert.IsTrue(resultado);
        }
    }
}