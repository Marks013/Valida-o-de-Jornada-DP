using System;
using System.Collections.Generic;
using System.Data;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using ExcelDataReader;
using OfficeOpenXml;
using ValidadorJornada.Core.Helpers;
using ValidadorJornada.Core.Models;

namespace ValidadorJornada.Core.Services
{
    public class ExcelValidatorService
    {
        private readonly ValidacaoLoteJornadaValidator _validator;
        private readonly object _validacaoLock = new();
        private const int IntervaloProgressoMs = 100;
        
        public ExcelValidatorService(ValidacaoLoteJornadaValidator validator)
        {
            _validator = validator;
            ExcelPackage.LicenseContext = LicenseContext.NonCommercial;
        }
        
        public Task<RelatorioValidacaoLote> ValidarArquivo(
            string caminhoArquivo,
            ValidacaoLoteConfig config,
            IProgress<ProgressoValidacao>? progresso = null)
        {
            return Task.Run(() =>
            {
                lock (_validacaoLock)
                    return ProcessarArquivo(Path.GetFullPath(caminhoArquivo), config, progresso);
            });
        }

        private RelatorioValidacaoLote ProcessarArquivo(
            string caminhoArquivo,
            ValidacaoLoteConfig config,
            IProgress<ProgressoValidacao>? progresso)
        {
            var cronometro = Stopwatch.StartNew();
            var relatorio = new RelatorioValidacaoLote
            {
                ArquivoOrigem = Path.GetFileName(caminhoArquivo)
            };
            
            System.Text.Encoding.RegisterProvider(System.Text.CodePagesEncodingProvider.Instance);
            
            _validator.ConfigurarValidacao(config);
            
            var formatoLegado = string.Equals(Path.GetExtension(caminhoArquivo), ".xls", StringComparison.OrdinalIgnoreCase);
            using var arquivo = AbrirPlanilha(caminhoArquivo);
            var ultimaGravacao = File.GetLastWriteTimeUtc(arquivo.SafeFileHandle);
            var tamanhoOriginal = arquivo.Length;

            using (var planilha = LerPrimeiraPlanilha(arquivo))
            {
                relatorio.NomePlanilha = planilha.TableName;
                relatorio.TodasLinhas = ExcelLoteHelper.LerLinhasParaValidacao(planilha, config);
            }

            relatorio.TotalLinhas = relatorio.TodasLinhas.Count;
            InformarProgresso(progresso, relatorio, 0, "Validando horários...");
            var proximoProgresso = cronometro.ElapsedMilliseconds + IntervaloProgressoMs;
            int contador = 0;
            foreach (var linha in relatorio.TodasLinhas)
            {
                contador++;
                
                linha.Resultado = linha.NaoSubordinadoHorario
                    ? new ValidationResult
                    {
                        Valido = true,
                        Mensagem = LinhaExcelValidacao.RotuloNaoSubordinadoHorario,
                        DuracaoCalculada = "00:00"
                    }
                    : _validator.ValidarHorariosArray(
                        linha.Horarios.ToArray(),
                        linha.LinhaSabado,
                        linha.JornadaReferenciaMinutos);
                
                if (linha.Resultado.Valido && !linha.TemAviso)
                    relatorio.Validos++;
                else if (linha.TemErro)
                    relatorio.Erros++;
                else if (linha.TemAviso)
                    relatorio.Avisos++;
                
                if (progresso != null && cronometro.ElapsedMilliseconds >= proximoProgresso)
                {
                    InformarProgresso(progresso, relatorio, contador, $"Validando linha {contador}/{relatorio.TotalLinhas}");
                    proximoProgresso = cronometro.ElapsedMilliseconds + IntervaloProgressoMs;
                }
            }

            var erros = relatorio.LinhasComErro;
            relatorio.Erros = erros.Count;
            GerarResumoJornadas(relatorio);

            if (!formatoLegado)
            {
                InformarProgresso(progresso, relatorio, contador, "Gravando a planilha...");
                arquivo.Position = 0;
                using var package = new ExcelPackage();
                package.Load(arquivo);
                AplicarCoresNoArquivo(package, relatorio);
                GerarAbaErros(package, relatorio, erros);
                SalvarPlanilha(package, caminhoArquivo, ultimaGravacao, tamanhoOriginal);
                relatorio.PlanilhaAtualizada = true;
            }

            relatorio.TempoProcessamento = cronometro.Elapsed;
            InformarProgresso(progresso, relatorio, contador, "Validação concluída!");
            return relatorio;
        }

        private static FileStream AbrirPlanilha(string caminhoArquivo)
        {
            try
            {
                return File.Open(caminhoArquivo, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
            }
            catch (IOException ex) when ((ex.HResult & 0xffff) == 32)
            {
                throw new IOException("A planilha está em uso. Feche-a no Excel e tente novamente.", ex);
            }
        }

        private static DataTable LerPrimeiraPlanilha(Stream arquivo)
        {
            using var reader = ExcelReaderFactory.CreateReader(arquivo, new ExcelReaderConfiguration { LeaveOpen = true });
            var dataset = reader.AsDataSet(new ExcelDataSetConfiguration
            {
                FilterSheet = (_, indice) => indice == 0
            });

            return dataset.Tables.Count > 0
                ? dataset.Tables[0]
                : throw new InvalidDataException("O arquivo não contém uma planilha para validar.");
        }

        private static void InformarProgresso(
            IProgress<ProgressoValidacao>? progresso,
            RelatorioValidacaoLote relatorio,
            int linhasProcessadas,
            string mensagem)
        {
            progresso?.Report(new ProgressoValidacao
            {
                LinhaAtual = linhasProcessadas,
                TotalLinhas = relatorio.TotalLinhas,
                Validos = relatorio.Validos,
                Erros = relatorio.Erros,
                Avisos = relatorio.Avisos,
                Mensagem = mensagem
            });
        }
        
        private void GerarResumoJornadas(RelatorioValidacaoLote relatorio)
        {
            foreach (var linha in relatorio.TodasLinhas.Where(l => l.NaoSubordinadoHorario || l.Horarios.Count >= 2))
            {
                var jornada = linha.JornadaCompleta;
                relatorio.JornadasRepetidas.TryGetValue(jornada, out var total);
                relatorio.JornadasRepetidas[jornada] = total + 1;
            }
        }

        private static void AplicarCoresNoArquivo(ExcelPackage package, RelatorioValidacaoLote relatorio)
        {
            var worksheet = package.Workbook.Worksheets[0];
            foreach (var linha in relatorio.TodasLinhas)
            {
                var rowIndex = linha.NumeroLinha;
                var celula = worksheet.Cells[rowIndex, 9];
                var celulaMensagem = worksheet.Cells[rowIndex, 15];

                if (linha.TemErro)
                {
                    celula.Style.Fill.PatternType = OfficeOpenXml.Style.ExcelFillStyle.Solid;
                    celula.Style.Fill.BackgroundColor.SetColor(System.Drawing.Color.FromArgb(255, 0, 0));
                    celulaMensagem.Value = linha.TipoErro;
                    celulaMensagem.Style.Font.Bold = true;
                    celulaMensagem.Style.Font.Color.SetColor(System.Drawing.Color.Red);
                }
                else if (linha.Resultado?.Valido == true)
                {
                    celula.Style.Fill.PatternType = OfficeOpenXml.Style.ExcelFillStyle.Solid;
                    celula.Style.Fill.BackgroundColor.SetColor(System.Drawing.Color.FromArgb(143, 240, 89));
                    celulaMensagem.Value = linha.Resultado.Mensagem;
                    celulaMensagem.Style.Font.Bold = false;
                    celulaMensagem.Style.Font.Color.SetColor(System.Drawing.Color.Green);
                }
            }
        }

        private static void SalvarPlanilha(
            ExcelPackage package,
            string caminhoArquivo,
            DateTime ultimaGravacao,
            long tamanhoOriginal)
        {
            var pasta = Path.GetDirectoryName(caminhoArquivo)!;
            var temporario = Path.Combine(pasta, $".jornadas-{Guid.NewGuid():N}.tmp");
            var backup = temporario + ".bak";

            try
            {
                using (var saida = File.Open(temporario, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    package.SaveAs(saida);
                    saida.Flush(flushToDisk: true);
                }

                var atual = new FileInfo(caminhoArquivo);
                if (!atual.Exists || atual.Length != tamanhoOriginal || atual.LastWriteTimeUtc != ultimaGravacao)
                    throw new IOException("A planilha foi alterada durante a validação. Abra o arquivo atualizado e tente novamente.");

                File.Replace(temporario, caminhoArquivo, backup);
                TentarRemoverTemporario(backup);
            }
            catch (Exception ex) when ((ex is IOException or UnauthorizedAccessException) && File.Exists(backup))
            {
                // Em uma falha parcial do Windows, o original pode estar apenas no backup.
                if (!File.Exists(caminhoArquivo))
                {
                    try
                    {
                        File.Move(backup, caminhoArquivo);
                    }
                    catch (Exception restauracao) when (restauracao is IOException or UnauthorizedAccessException)
                    {
                        throw new IOException($"Não foi possível restaurar a planilha. O arquivo original está em {backup}.", restauracao);
                    }
                }
                else
                {
                    throw new IOException($"A gravação falhou. O arquivo original está em {backup}.", ex);
                }

                throw;
            }
            catch (UnauthorizedAccessException ex)
            {
                throw new IOException("Sem permissão para atualizar a planilha. Verifique se o arquivo ou a pasta é somente leitura.", ex);
            }
            finally
            {
                TentarRemoverTemporario(temporario);
            }
        }

        private static void TentarRemoverTemporario(string caminho)
        {
            try
            {
                File.Delete(caminho);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Debug.WriteLine(ex.Message);
            }
        }

        private void GerarAbaErros(
            ExcelPackage package,
            RelatorioValidacaoLote relatorio,
            IReadOnlyList<LinhaExcelValidacao> erros)
        {
            var abaExistente = package.Workbook.Worksheets["Erros_Validacao"];
            if (abaExistente != null)
            {
                package.Workbook.Worksheets.Delete(abaExistente);
            }
            
            var abaErros = package.Workbook.Worksheets.Add("Erros_Validacao");
            
            abaErros.Cells["A1:M1"].Merge = true;
            abaErros.Cells["A1"].Value = "RELATÓRIO DE ERROS DE HORÁRIO";
            abaErros.Cells["A1"].Style.Font.Bold = true;
            abaErros.Cells["A1"].Style.Font.Size = 14;
            abaErros.Cells["A1"].Style.HorizontalAlignment = OfficeOpenXml.Style.ExcelHorizontalAlignment.Center;
            abaErros.Cells["A1"].Style.Fill.PatternType = OfficeOpenXml.Style.ExcelFillStyle.Solid;
            abaErros.Cells["A1"].Style.Fill.BackgroundColor.SetColor(System.Drawing.Color.LightGray);
            abaErros.Row(1).Height = 30;
            
            bool temNomes = erros.Any(l => !string.IsNullOrWhiteSpace(l.Nome));
            
            if (temNomes)
            {
                abaErros.Cells["A2"].Value = "Matrícula";
                abaErros.Cells["B2"].Value = "Nome";
                abaErros.Cells["C2"].Value = "Cargo";
                abaErros.Cells["D2"].Value = "Jornada Completa";
                abaErros.Cells["E2"].Value = "Tipo de Erro";
            }
            else
            {
                abaErros.Cells["A2"].Value = "Código";
                abaErros.Cells["B2"].Value = "Jornada Completa";
                abaErros.Cells["C2"].Value = "Tipo de Erro";
            }
            
            abaErros.Cells["A2:E2"].Style.Font.Bold = true;
            abaErros.Cells["A2:E2"].Style.Fill.PatternType = OfficeOpenXml.Style.ExcelFillStyle.Solid;
            abaErros.Cells["A2:E2"].Style.Fill.BackgroundColor.SetColor(System.Drawing.Color.LightGray);
            abaErros.Cells["A2:E2"].Style.HorizontalAlignment = OfficeOpenXml.Style.ExcelHorizontalAlignment.Center;
            abaErros.Row(2).Height = 25;
            
            int linha = 3;
            
            if (erros.Count == 0)
            {
                var colFinal = temNomes ? "E" : "C";
                abaErros.Cells[$"A3:{colFinal}3"].Merge = true;
                abaErros.Cells["A3"].Value = "Nenhum erro encontrado!";
                abaErros.Cells["A3"].Style.HorizontalAlignment = OfficeOpenXml.Style.ExcelHorizontalAlignment.Center;
                abaErros.Cells["A3"].Style.Fill.PatternType = OfficeOpenXml.Style.ExcelFillStyle.Solid;
                abaErros.Cells["A3"].Style.Fill.BackgroundColor.SetColor(System.Drawing.Color.FromArgb(143, 240, 89));
                abaErros.Cells["A3"].Style.Font.Bold = true;
                abaErros.Row(3).Height = 25;
            }
            else
            {
                foreach (var erro in erros)
                {
                    if (temNomes)
                    {
                        abaErros.Cells[linha, 1].Value = erro.Matricula;
                        abaErros.Cells[linha, 2].Value = erro.Nome;
                        abaErros.Cells[linha, 3].Value = erro.Cargo;
                        abaErros.Cells[linha, 4].Value = erro.JornadaCompleta;
                        abaErros.Cells[linha, 5].Value = erro.TipoErro;
                        abaErros.Cells[linha, 5].Style.Font.Color.SetColor(System.Drawing.Color.Red);
                        abaErros.Cells[linha, 5].Style.Font.Bold = true;
                        
                        if (linha % 2 == 1)
                        {
                            abaErros.Cells[$"A{linha}:E{linha}"].Style.Fill.PatternType = OfficeOpenXml.Style.ExcelFillStyle.Solid;
                            abaErros.Cells[$"A{linha}:E{linha}"].Style.Fill.BackgroundColor.SetColor(System.Drawing.Color.FromArgb(240, 240, 240));
                        }
                    }
                    else
                    {
                        abaErros.Cells[linha, 1].Value = erro.Matricula;
                        abaErros.Cells[linha, 2].Value = erro.JornadaCompleta;
                        abaErros.Cells[linha, 3].Value = erro.TipoErro;
                        abaErros.Cells[linha, 3].Style.Font.Color.SetColor(System.Drawing.Color.Red);
                        abaErros.Cells[linha, 3].Style.Font.Bold = true;
                        
                        if (linha % 2 == 1)
                        {
                            abaErros.Cells[$"A{linha}:C{linha}"].Style.Fill.PatternType = OfficeOpenXml.Style.ExcelFillStyle.Solid;
                            abaErros.Cells[$"A{linha}:C{linha}"].Style.Fill.BackgroundColor.SetColor(System.Drawing.Color.FromArgb(240, 240, 240));
                        }
                    }
                    
                    linha++;
                }
                
                var colFinal = temNomes ? "E" : "C";
                abaErros.Cells[$"A2:{colFinal}{linha - 1}"].Style.Border.Top.Style = OfficeOpenXml.Style.ExcelBorderStyle.Thin;
                abaErros.Cells[$"A2:{colFinal}{linha - 1}"].Style.Border.Bottom.Style = OfficeOpenXml.Style.ExcelBorderStyle.Thin;
                abaErros.Cells[$"A2:{colFinal}{linha - 1}"].Style.Border.Left.Style = OfficeOpenXml.Style.ExcelBorderStyle.Thin;
                abaErros.Cells[$"A2:{colFinal}{linha - 1}"].Style.Border.Right.Style = OfficeOpenXml.Style.ExcelBorderStyle.Thin;
            }
            
            GerarResumoJornadasAba(abaErros, relatorio, linha + 1, temNomes);
            
            if (temNomes)
            {
                abaErros.Column(1).Width = 12;
                abaErros.Column(2).Width = 30;
                abaErros.Column(3).Width = 25;
                abaErros.Column(4).Width = 35;
                abaErros.Column(5).Width = 50;
            }
            else
            {
                abaErros.Column(1).Width = 15;
                abaErros.Column(2).Width = 40;
                abaErros.Column(3).Width = 60;
            }
        }
        
        private void GerarResumoJornadasAba(ExcelWorksheet ws, RelatorioValidacaoLote relatorio, int linhaInicio, bool temNomes)
        {
            if (!relatorio.JornadasRepetidas.Any()) return;
            
            var linha = linhaInicio + 1;
            var colFinal = temNomes ? "E" : "C";
            
            ws.Cells[$"A{linha}:{colFinal}{linha}"].Merge = true;
            ws.Cells[$"A{linha}"].Value = "RESUMO - JORNADAS REPETIDAS";
            ws.Cells[$"A{linha}"].Style.Font.Bold = true;
            ws.Cells[$"A{linha}"].Style.Font.Size = 12;
            ws.Cells[$"A{linha}"].Style.HorizontalAlignment = OfficeOpenXml.Style.ExcelHorizontalAlignment.Center;
            ws.Cells[$"A{linha}"].Style.Fill.PatternType = OfficeOpenXml.Style.ExcelFillStyle.Solid;
            ws.Cells[$"A{linha}"].Style.Fill.BackgroundColor.SetColor(System.Drawing.Color.LightGray);
            ws.Row(linha).Height = 22;
            linha++;
            
            ws.Cells[$"A{linha}"].Value = "Jornada Completa";
            
            if (temNomes)
            {
                ws.Cells[$"B{linha}:E{linha}"].Merge = true;
                ws.Cells[$"B{linha}"].Value = "Quantidade";
            }
            else
            {
                ws.Cells[$"B{linha}:C{linha}"].Merge = true;
                ws.Cells[$"B{linha}"].Value = "Quantidade";
            }
            
            ws.Cells[$"A{linha}:{colFinal}{linha}"].Style.Font.Bold = true;
            ws.Cells[$"A{linha}:{colFinal}{linha}"].Style.Fill.PatternType = OfficeOpenXml.Style.ExcelFillStyle.Solid;
            ws.Cells[$"A{linha}:{colFinal}{linha}"].Style.Fill.BackgroundColor.SetColor(System.Drawing.Color.LightGray);
            ws.Row(linha).Height = 20;
            linha++;
            
            foreach (var jornada in relatorio.JornadasRepetidas.OrderByDescending(x => x.Value))
            {
                ws.Cells[linha, 1].Value = jornada.Key;
                
                if (temNomes)
                {
                    ws.Cells[$"B{linha}:E{linha}"].Merge = true;
                    ws.Cells[$"B{linha}"].Value = jornada.Value;
                    ws.Cells[$"B{linha}"].Style.HorizontalAlignment = OfficeOpenXml.Style.ExcelHorizontalAlignment.Center;
                }
                else
                {
                    ws.Cells[$"B{linha}:C{linha}"].Merge = true;
                    ws.Cells[$"B{linha}"].Value = jornada.Value;
                    ws.Cells[$"B{linha}"].Style.HorizontalAlignment = OfficeOpenXml.Style.ExcelHorizontalAlignment.Center;
                }
                
                if (linha % 2 == 0)
                {
                    ws.Cells[$"A{linha}:{colFinal}{linha}"].Style.Fill.PatternType = OfficeOpenXml.Style.ExcelFillStyle.Solid;
                    ws.Cells[$"A{linha}:{colFinal}{linha}"].Style.Fill.BackgroundColor.SetColor(System.Drawing.Color.FromArgb(240, 240, 240));
                }
                
                linha++;
            }

            ws.Cells[linha, 1].Value = "Total de validações";
            if (temNomes)
            {
                ws.Cells[$"B{linha}:E{linha}"].Merge = true;
                ws.Cells[$"B{linha}"].Value = relatorio.TotalJornadasValidadas;
                ws.Cells[$"B{linha}"].Style.HorizontalAlignment = OfficeOpenXml.Style.ExcelHorizontalAlignment.Center;
            }
            else
            {
                ws.Cells[$"B{linha}:C{linha}"].Merge = true;
                ws.Cells[$"B{linha}"].Value = relatorio.TotalJornadasValidadas;
                ws.Cells[$"B{linha}"].Style.HorizontalAlignment = OfficeOpenXml.Style.ExcelHorizontalAlignment.Center;
            }

            ws.Cells[$"A{linha}:{colFinal}{linha}"].Style.Font.Bold = true;
            ws.Cells[$"A{linha}:{colFinal}{linha}"].Style.Fill.PatternType = OfficeOpenXml.Style.ExcelFillStyle.Solid;
            ws.Cells[$"A{linha}:{colFinal}{linha}"].Style.Fill.BackgroundColor.SetColor(System.Drawing.Color.LightGray);
        }
    }
}
