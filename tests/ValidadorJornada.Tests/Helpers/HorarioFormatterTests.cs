using Microsoft.VisualStudio.TestTools.UnitTesting;
using ValidadorJornada.Core.Helpers;

namespace ValidadorJornada.Tests.Helpers
{
    [TestClass]
    public class HorarioFormatterTests
    {
        [TestMethod]
        public void FormatarHorarios_SemFormato_AdicionaDoisPontos()
        {
            // Arrange
            var input = "0800 1200";

            // Act
            var resultado = HorarioFormatter.FormatarHorarios(input);

            // Assert
            Assert.AreEqual("08:00 12:00", resultado);
        }

        [TestMethod]
        public void FormatarHorarios_JaFormatado_MantemFormatacao()
        {
            // Arrange
            var input = "08:00 12:00";

            // Act
            var resultado = HorarioFormatter.FormatarHorarios(input);

            // Assert
            Assert.AreEqual("08:00 12:00", resultado);
        }

        [TestMethod]
        public void FormatarHorarios_TresDigitos_FormataCorretamente()
        {
            // Arrange
            var input = "800";

            // Act
            var resultado = HorarioFormatter.FormatarHorarios(input);

            // Assert
            Assert.AreEqual("08:00", resultado);
        }

        [TestMethod]
        public void FormatarHorarios_UmDigito_FormataCorretamente()
        {
            // Arrange
            var input = "8";

            // Act
            var resultado = HorarioFormatter.FormatarHorarios(input);

            // Assert
            Assert.AreEqual("08:00", resultado);
        }

        [TestMethod]
        public void FormatarHorarios_Misto_FormataCorretamente()
        {
            // Arrange
            var input = "8:00 1200 13:30 1700";

            // Act
            var resultado = HorarioFormatter.FormatarHorarios(input);

            // Assert
            Assert.AreEqual("08:00 12:00 13:30 17:00", resultado);
        }

        [TestMethod]
        public void PrecisaFormatar_SemFormato_RetornaTrue()
        {
            // Arrange
            var input = "0800 1200";

            // Act
            var resultado = HorarioFormatter.PrecisaFormatar(input);

            // Assert
            Assert.IsTrue(resultado);
        }

        [TestMethod]
        public void PrecisaFormatar_JaFormatado_RetornaFalse()
        {
            // Arrange
            var input = "08:00 12:00";

            // Act
            var resultado = HorarioFormatter.PrecisaFormatar(input);

            // Assert
            Assert.IsFalse(resultado);
        }
    }

    [TestClass]
    public class InputValidatorTests
    {
        [TestMethod]
        public void IsCaractereValido_Digito_RetornaTrue()
        {
            Assert.IsTrue(InputValidator.IsCaractereValido('5'));
        }

        [TestMethod]
        public void IsCaractereValido_DoisPontos_RetornaTrue()
        {
            Assert.IsTrue(InputValidator.IsCaractereValido(':'));
        }

        [TestMethod]
        public void IsCaractereValido_Espaco_RetornaTrue()
        {
            Assert.IsTrue(InputValidator.IsCaractereValido(' '));
        }

        [TestMethod]
        public void IsCaractereValido_Letra_RetornaFalse()
        {
            Assert.IsFalse(InputValidator.IsCaractereValido('A'));
        }

        [TestMethod]
        public void RemoverCaracteresInvalidos_ComLetras_RemoveLetras()
        {
            // Arrange
            var input = "08h00min";

            // Act
            var resultado = InputValidator.RemoverCaracteresInvalidos(input);

            // Assert
            Assert.AreEqual("0800", resultado);
        }

        [TestMethod]
        public void ContemApenasCaracteresValidos_Valido_RetornaTrue()
        {
            // Arrange
            var input = "08:00 12:00";

            // Act
            var resultado = InputValidator.ContemApenasCaracteresValidos(input);

            // Assert
            Assert.IsTrue(resultado);
        }

        [TestMethod]
        public void ContemApenasCaracteresValidos_ComLetras_RetornaFalse()
        {
            // Arrange
            var input = "08h00 12h00";

            // Act
            var resultado = InputValidator.ContemApenasCaracteresValidos(input);

            // Assert
            Assert.IsFalse(resultado);
        }

        [TestMethod]
        public void ValidarFormatoHorario_FormatoCorreto_RetornaTrue()
        {
            // Arrange
            var horario = "08:30";

            // Act
            var resultado = InputValidator.ValidarFormatoHorario(horario);

            // Assert
            Assert.IsTrue(resultado);
        }

        [TestMethod]
        public void ValidarFormatoHorario_HoraInvalida_RetornaFalse()
        {
            // Arrange
            var horario = "25:00";

            // Act
            var resultado = InputValidator.ValidarFormatoHorario(horario);

            // Assert
            Assert.IsFalse(resultado);
        }

        [TestMethod]
        public void ValidarFormatoHorario_MinutoInvalido_RetornaFalse()
        {
            // Arrange
            var horario = "12:60";

            // Act
            var resultado = InputValidator.ValidarFormatoHorario(horario);

            // Assert
            Assert.IsFalse(resultado);
        }

        [TestMethod]
        public void ValidarQuantidadeHorarios_DoisHorarios_Valido()
        {
            // Arrange
            var input = "08:00 12:00";

            // Act
            var (valido, mensagem) = InputValidator.ValidarQuantidadeHorarios(input);

            // Assert
            Assert.IsTrue(valido);
            Assert.AreEqual(string.Empty, mensagem);
        }

        [TestMethod]
        public void ValidarQuantidadeHorarios_QuatroHorarios_Valido()
        {
            // Arrange
            var input = "08:00 12:00 13:00 17:00";

            // Act
            var (valido, mensagem) = InputValidator.ValidarQuantidadeHorarios(input);

            // Assert
            Assert.IsTrue(valido);
            Assert.AreEqual(string.Empty, mensagem);
        }

        [TestMethod]
        public void ValidarQuantidadeHorarios_TresHorarios_Invalido()
        {
            // Arrange
            var input = "08:00 12:00 17:00";

            // Act
            var (valido, mensagem) = InputValidator.ValidarQuantidadeHorarios(input);

            // Assert
            Assert.IsFalse(valido);
            Assert.IsTrue(mensagem.Contains("Digite 2 ou 4 horários"));
        }

        [TestMethod]
        public void ValidarQuantidadeHorarios_Vazio_Invalido()
        {
            // Arrange
            var input = "";

            // Act
            var (valido, mensagem) = InputValidator.ValidarQuantidadeHorarios(input);

            // Assert
            Assert.IsFalse(valido);
            Assert.AreEqual("Digite os horários", mensagem);
        }
    }
}
