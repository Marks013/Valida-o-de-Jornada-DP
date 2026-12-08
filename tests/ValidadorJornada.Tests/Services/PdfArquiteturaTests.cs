using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ValidadorJornada.Core.Helpers;
using ValidadorJornada.Core.Models;
using ValidadorJornada.Core.Services;

namespace ValidadorJornada.Tests.Services
{
    [TestClass]
    public class PdfArquiteturaTests
    {
        [TestMethod]
        public void PdfIndividual_GeraDocumentoComBibliotecaNativa()
        {
            var arquitetura = Environment.GetEnvironmentVariable("VALIDADOR_TEST_ARCH");
            if (!string.IsNullOrEmpty(arquitetura))
            {
                Assert.AreEqual(arquitetura, RuntimeInformation.ProcessArchitecture.ToString().ToLowerInvariant());
                Assert.AreEqual(10, Environment.Version.Major);
            }

            var jornada = new JornadaEditavel
            {
                Jornada = "07:50 11:44 13:00 17:30",
                Codigo = "J824",
                Matricula = "100",
                Nome = "João de Sá",
                Cargo = "Auxiliar",
                DataAlteracao = new DateTime(2026, 12, 7)
            };

            var bytes = PdfHelper.CreateJornadasDocumentIndividual(new List<JornadaEditavel> { jornada }, jornada.DataAlteracao);
            VerificarPdf(bytes);
        }

        [DataTestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public void PdfLote_GeraRelatorioResumidoEDetalhado(bool detalhado)
        {
            var pasta = Directory.CreateTempSubdirectory("jornada-pdf-");
            try
            {
                using var codigos = new CodigoService(pasta.FullName);
                var validator = new ValidacaoLoteJornadaValidator(new JornadaConfig(), codigos);
                var service = new ValidacaoLoteService(new ExcelValidatorService(validator));
                var relatorio = new RelatorioValidacaoLote
                {
                    ArquivoOrigem = "teste.xlsx",
                    NomePlanilha = "Jornadas",
                    TotalLinhas = 1,
                    Validos = 1,
                    JornadasRepetidas = new Dictionary<string, int> { ["07:50 11:44 13:00 17:30"] = 1 }
                };
                var destino = Path.Combine(pasta.FullName, "relatorio.pdf");

                service.GerarRelatorioPDF(relatorio, destino, detalhado);

                VerificarPdf(File.ReadAllBytes(destino));
            }
            finally
            {
                pasta.Delete(recursive: true);
            }
        }

        private static void VerificarPdf(byte[] bytes)
        {
            Assert.IsTrue(bytes.Length > 128);
            Assert.AreEqual("%PDF-", Encoding.ASCII.GetString(bytes, 0, 5));
            StringAssert.Contains(Encoding.ASCII.GetString(bytes, bytes.Length - 64, 64), "%%EOF");
        }
    }
}
