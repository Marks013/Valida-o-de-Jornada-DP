using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Data;
using ValidadorJornada.Core.Helpers;
using ValidadorJornada.Core.Models;

namespace ValidadorJornada.Tests.Helpers
{
    [TestClass]
    public class ExcelLoteHelperTests
    {
        [TestMethod]
        public void NormalizarHorario_DecimalExcelComImprecisao_RetornaMinutoArredondado()
        {
            var resultado = ExcelLoteHelper.NormalizarHorario(".5659722");

            Assert.AreEqual("13:35", resultado);
        }

        [TestMethod]
        public void NormalizarHorario_DecimalForaDaTolerancia_NaoArredondaParaOutroMinuto()
        {
            var resultado = ExcelLoteHelper.NormalizarHorario(".5657");

            Assert.AreEqual("13:34", resultado);
        }

        [TestMethod]
        public void NormalizarHorario_TextoMinutoCheio_NaoAplicaHeuristicaAmpla()
        {
            var resultado = ExcelLoteHelper.NormalizarHorario("13:59");

            Assert.AreEqual("13:59", resultado);
        }

        [TestMethod]
        public void NormalizarHorario_TextoComSegundosDentroDaTolerancia_AjustaMinuto()
        {
            var resultado = ExcelLoteHelper.NormalizarHorario("13:34:59.9980800");

            Assert.AreEqual("13:35", resultado);
        }

        [TestMethod]
        public void LerLinhasParaValidacao_DateTimeQuaseNoProximoMinuto_NaoTruncaHorario()
        {
            var planilha = CriarPlanilhaPadrao();
            planilha.Rows.Add(
                "7376",
                "-",
                "KATRYN FERNANDA CHIQUITO SARTORI",
                DBNull.Value,
                "CAIXA",
                DBNull.Value,
                DBNull.Value,
                DBNull.Value,
                new DateTime(1899, 12, 30, 13, 34, 59, 900),
                "-",
                new DateTime(1899, 12, 30, 17, 0, 0),
                new DateTime(1899, 12, 30, 18, 15, 0),
                "-",
                new DateTime(1899, 12, 30, 22, 10, 0));

            var linhas = ExcelLoteHelper.LerLinhasParaValidacao(
                planilha,
                new ValidacaoLoteConfig { LinhaInicio = 1 });

            Assert.AreEqual(1, linhas.Count);
            CollectionAssert.AreEqual(
                new[] { "13:35", "17:00", "18:15", "22:10" },
                linhas[0].Horarios);
            Assert.AreEqual("13:35 17:00 18:15 22:10", linhas[0].HorariosOriginais);
        }

        [TestMethod]
        public void LerLinhasParaValidacao_TimeSpanDoExcelQuaseNoProximoMinuto_NaoTruncaHorario()
        {
            var planilha = CriarPlanilhaPadrao();
            planilha.Rows.Add(
                "7376",
                "-",
                "KATRYN FERNANDA CHIQUITO SARTORI",
                DBNull.Value,
                "CAIXA",
                DBNull.Value,
                DBNull.Value,
                DBNull.Value,
                new TimeSpan(0, 13, 34, 59, 998),
                "-",
                new TimeSpan(17, 0, 0),
                new TimeSpan(18, 15, 0),
                "-",
                new TimeSpan(22, 10, 0));

            var linhas = ExcelLoteHelper.LerLinhasParaValidacao(
                planilha,
                new ValidacaoLoteConfig { LinhaInicio = 1 });

            Assert.AreEqual(1, linhas.Count);
            CollectionAssert.AreEqual(
                new[] { "13:35", "17:00", "18:15", "22:10" },
                linhas[0].Horarios);
        }

        [TestMethod]
        public void LerLinhasParaValidacao_QuatroHorariosZeradosComNome_RetornaNaoSubordinado()
        {
            var planilha = CriarPlanilhaPadrao();
            planilha.Rows.Add(
                "7376",
                "-",
                "KATRYN FERNANDA CHIQUITO SARTORI",
                DBNull.Value,
                "CAIXA",
                DBNull.Value,
                DBNull.Value,
                DBNull.Value,
                new TimeSpan(0, 0, 0),
                "-",
                new TimeSpan(0, 0, 0),
                new TimeSpan(0, 0, 0),
                "-",
                new TimeSpan(0, 0, 0));

            var linhas = ExcelLoteHelper.LerLinhasParaValidacao(
                planilha,
                new ValidacaoLoteConfig { LinhaInicio = 1 });

            Assert.AreEqual(1, linhas.Count);
            Assert.IsTrue(linhas[0].NaoSubordinadoHorario);
            Assert.AreEqual("00:00 00:00 00:00 00:00", linhas[0].HorariosOriginais);
            Assert.AreEqual(LinhaExcelValidacao.RotuloNaoSubordinadoHorario, linhas[0].JornadaCompleta);
        }

        [TestMethod]
        public void LerLinhasParaValidacao_LinhaSabadoSemNome_RetornaComDadosDaLinhaAnterior()
        {
            var planilha = CriarPlanilhaPadrao();
            planilha.Rows.Add(
                "7205",
                "-",
                "YARA VIEIRA MENDONCA",
                DBNull.Value,
                "BALCONISTA",
                DBNull.Value,
                DBNull.Value,
                DBNull.Value,
                new TimeSpan(7, 30, 0),
                "-",
                new TimeSpan(11, 30, 0),
                new TimeSpan(13, 30, 0),
                "-",
                new TimeSpan(16, 50, 0));
            planilha.Rows.Add(
                DBNull.Value,
                DBNull.Value,
                DBNull.Value,
                DBNull.Value,
                DBNull.Value,
                DBNull.Value,
                DBNull.Value,
                "Sábado:",
                new TimeSpan(7, 30, 0),
                "-",
                new TimeSpan(11, 30, 0),
                new TimeSpan(13, 30, 0),
                "-",
                new TimeSpan(16, 50, 0));

            var linhas = ExcelLoteHelper.LerLinhasParaValidacao(
                planilha,
                new ValidacaoLoteConfig { LinhaInicio = 1 });

            Assert.AreEqual(2, linhas.Count);
            Assert.AreEqual(2, linhas[1].NumeroLinha);
            Assert.AreEqual("7205", linhas[1].Matricula);
            Assert.AreEqual("YARA VIEIRA MENDONCA", linhas[1].Nome);
            Assert.AreEqual("BALCONISTA - Sábado", linhas[1].Cargo);
            Assert.IsTrue(linhas[1].LinhaSabado);
            Assert.AreEqual(440, linhas[1].JornadaReferenciaMinutos);
            CollectionAssert.AreEqual(
                new[] { "07:30", "11:30", "13:30", "16:50" },
                linhas[1].Horarios);
        }

        private static DataTable CriarPlanilhaPadrao()
        {
            var planilha = new DataTable();
            for (var i = 0; i < 14; i++)
            {
                planilha.Columns.Add($"Col{i}", typeof(object));
            }

            return planilha;
        }
    }
}
