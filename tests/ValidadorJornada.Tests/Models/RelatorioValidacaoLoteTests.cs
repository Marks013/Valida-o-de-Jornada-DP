using Microsoft.VisualStudio.TestTools.UnitTesting;
using ValidadorJornada.Core.Models;

namespace ValidadorJornada.Tests.Models
{
    [TestClass]
    public class RelatorioValidacaoLoteTests
    {
        [TestMethod]
        public void LinhasComErro_MesmoColaboradorJornadaMensagem_RemoveDuplicidade()
        {
            var relatorio = new RelatorioValidacaoLote();
            var resultado = new ValidationResult
            {
                Valido = false,
                Mensagem = "Duração não válida: 06:00"
            };

            relatorio.TodasLinhas.Add(new LinhaExcelValidacao
            {
                NumeroLinha = 10,
                Matricula = "7707",
                Nome = "ROGERIO SANTOS DE MENESES",
                Cargo = "BALCONISTA",
                Horarios = new() { "09:00", "12:00", "13:00", "16:00" },
                Resultado = resultado
            });

            relatorio.TodasLinhas.Add(new LinhaExcelValidacao
            {
                NumeroLinha = 11,
                Matricula = "7707",
                Nome = "ROGERIO SANTOS DE MENESES",
                Cargo = "BALCONISTA - Sábado",
                Horarios = new() { "09:00", "12:00", "13:00", "16:00" },
                Resultado = resultado
            });

            Assert.AreEqual(1, relatorio.LinhasComErro.Count);
            Assert.AreEqual(10, relatorio.LinhasComErro[0].NumeroLinha);
        }

        [TestMethod]
        public void IdentificacaoColaborador_ComMatriculaENome_RetornaMatriculaMaisNome()
        {
            var linha = new LinhaExcelValidacao
            {
                Matricula = "7707",
                Nome = "ROGERIO SANTOS DE MENESES"
            };

            Assert.AreEqual("7707 - ROGERIO SANTOS DE MENESES", linha.IdentificacaoColaborador);
        }
    }
}
