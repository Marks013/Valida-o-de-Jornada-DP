using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using ValidadorJornada.Core.Models;

namespace ValidadorJornada.Core.Services
{
    public class ValidacaoLoteService
    {
        private readonly ExcelValidatorService _excelValidator;
        
        public ValidacaoLoteService(ExcelValidatorService excelValidator)
        {
            _excelValidator = excelValidator;
            QuestPDF.Settings.License = LicenseType.Community;
        }
        
        public async Task<RelatorioValidacaoLote> ExecutarValidacao(
            string caminhoArquivo,
            ValidacaoLoteConfig config,
            IProgress<ProgressoValidacao>? progresso = null)
        {
            if (!File.Exists(caminhoArquivo))
                throw new FileNotFoundException("Arquivo não encontrado", caminhoArquivo);
            
            var extensao = Path.GetExtension(caminhoArquivo).ToLower();
            if (extensao != ".xlsx" && extensao != ".xls")
                throw new InvalidOperationException("Formato de arquivo não suportado");
            
            return await _excelValidator.ValidarArquivo(caminhoArquivo, config, progresso);
        }
        
        public void GerarRelatorioPDF(RelatorioValidacaoLote relatorio, string caminhoSaida, bool pdfDetalhado = false)
        {
            var erros = relatorio.LinhasComErro;
            Document.Create(container =>
            {
                container.Page(page =>
                {
                    page.Size(PageSizes.A4);
                    page.Margin(30);
                    page.PageColor(Colors.White);
                    page.DefaultTextStyle(x => x.FontSize(10).FontFamily("Arial"));
                    
                    page.Header().Element(ComporCabecalho);
                    page.Content().Element(c => ComporConteudo(c, relatorio, erros, pdfDetalhado));
                    page.Footer().AlignCenter().Text(t =>
                    {
                        t.CurrentPageNumber();
                        t.Span(" / ");
                        t.TotalPages();
                    });
                });
            }).GeneratePdf(caminhoSaida);
        }
        
        private void ComporCabecalho(IContainer container)
        {
            container.Row(row =>
            {
                row.RelativeItem().Column(col =>
                {
                    col.Item().Text("RELATÓRIO DE VALIDAÇÃO DE JORNADAS")
                        .FontSize(16).Bold().FontColor(Colors.Blue.Darken2);
                    col.Item().Text($"Gerado em: {DateTime.Now:dd/MM/yyyy HH:mm}")
                        .FontSize(9).FontColor(Colors.Grey.Darken1);
                });
            });
        }
        
        private void ComporConteudo(
            IContainer container, RelatorioValidacaoLote relatorio,
            IReadOnlyList<LinhaExcelValidacao> erros, bool pdfDetalhado)
        {
            container.Column(col =>
            {
                col.Item().PaddingTop(10).Element(c => ComporResumo(c, relatorio));
                
                if (erros.Count > 0)
                {
                    col.Item().PaddingTop(15).Element(c => ComporErros(c, erros, relatorio.Erros));
                }
                
                if (relatorio.JornadasRepetidas.Any())
                {
                    col.Item().PaddingTop(15).Element(c =>
                    {
                        if (pdfDetalhado)
                            ComporJornadasDetalhadas(c, relatorio);
                        else
                            ComporJornadasRepetidas(c, relatorio);
                    });
                }
            });
        }
        
        private void ComporResumo(IContainer container, RelatorioValidacaoLote relatorio)
        {
            container.Column(col =>
            {
                col.Item().Text("RESUMO GERAL").FontSize(12).Bold();
                col.Item().PaddingTop(5).Row(row =>
                {
                    row.RelativeItem().Text($"Arquivo: {relatorio.ArquivoOrigem}");
                    row.RelativeItem().Text($"Planilha: {relatorio.NomePlanilha}");
                });
                col.Item().PaddingTop(3).Row(row =>
                {
                    row.RelativeItem().Text($"Total: {relatorio.TotalLinhas} linhas");
                    row.RelativeItem().Text($"Tempo: {relatorio.TempoProcessamento.TotalSeconds:F1}s");
                });
                col.Item().PaddingTop(3).Row(row =>
                {
                    row.RelativeItem().Text($"✅ Válidos: {relatorio.Validos}").FontColor(Colors.Green.Darken2);
                    row.RelativeItem().Text($"❌ Erros: {relatorio.Erros}").FontColor(Colors.Red.Darken1);
                    row.RelativeItem().Text($"⚠️ Avisos: {relatorio.Avisos}").FontColor(Colors.Orange.Darken1);
                });
                col.Item().PaddingTop(3).Text($"Taxa de sucesso: {relatorio.PercentualSucesso:F1}%")
                    .FontColor(relatorio.PercentualSucesso >= 90 ? Colors.Green.Darken2 : Colors.Orange.Darken2);
            });
        }
        
        private void ComporErros(IContainer container, IReadOnlyList<LinhaExcelValidacao> erros, int totalErros)
        {
            bool temNomes = erros.Any(l => !string.IsNullOrWhiteSpace(l.Nome));
            
            container.Column(col =>
            {
                col.Item().Text($"DETALHAMENTO DOS ERROS ({totalErros})").FontSize(12).Bold();
                col.Item().PaddingTop(5).Table(table =>
                {
                    if (temNomes)
                    {
                        table.ColumnsDefinition(cols =>
                        {
                            cols.RelativeColumn(2);
                            cols.RelativeColumn(2);
                            cols.RelativeColumn(3);
                        });
                        
                        table.Header(header =>
                        {
                            header.Cell().Background(Colors.Grey.Lighten2).Padding(5).Text("Matrícula / Nome").Bold();
                            header.Cell().Background(Colors.Grey.Lighten2).Padding(5).Text("Jornada").Bold();
                            header.Cell().Background(Colors.Grey.Lighten2).Padding(5).Text("Erro").Bold();
                        });
                        
                        foreach (var erro in erros.Take(50))
                        {
                            table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten3).Padding(5).Text(erro.IdentificacaoColaborador);
                            table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten3).Padding(5).Text(erro.JornadaCompleta);
                            table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten3).Padding(5).Text(erro.TipoErro).FontSize(8);
                        }
                    }
                    else
                    {
                        table.ColumnsDefinition(cols =>
                        {
                            cols.RelativeColumn(1);
                            cols.RelativeColumn(2);
                            cols.RelativeColumn(3);
                        });
                        
                        table.Header(header =>
                        {
                            header.Cell().Background(Colors.Grey.Lighten2).Padding(5).Text("Código").Bold();
                            header.Cell().Background(Colors.Grey.Lighten2).Padding(5).Text("Jornada").Bold();
                            header.Cell().Background(Colors.Grey.Lighten2).Padding(5).Text("Erro").Bold();
                        });
                        
                        foreach (var erro in erros.Take(50))
                        {
                            table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten3).Padding(5).Text(erro.Matricula ?? "");
                            table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten3).Padding(5).Text(erro.JornadaCompleta);
                            table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten3).Padding(5).Text(erro.TipoErro).FontSize(8);
                        }
                    }
                });
                
                if (erros.Count > 50)
                {
                    col.Item().PaddingTop(5).Text($"... e mais {erros.Count - 50} erros")
                        .FontSize(9).Italic().FontColor(Colors.Grey.Darken1);
                }
            });
        }
        
        private void ComporJornadasRepetidas(IContainer container, RelatorioValidacaoLote relatorio)
        {
            container.Column(col =>
            {
                col.Item().Text("JORNADAS MAIS FREQUENTES").FontSize(12).Bold();
                col.Item().PaddingTop(5).Table(table =>
                {
                    table.ColumnsDefinition(cols =>
                    {
                        cols.RelativeColumn(3);
                        cols.RelativeColumn(1);
                    });
                    
                    table.Header(header =>
                    {
                        header.Cell().Background(Colors.Grey.Lighten2).Padding(5).Text("Jornada").Bold();
                        header.Cell().Background(Colors.Grey.Lighten2).Padding(5).Text("Colaboradores").Bold();
                    });
                    
                    foreach (var jornada in relatorio.JornadasRepetidas.OrderByDescending(j => j.Value).Take(20))
                    {
                        table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten3).Padding(5).Text(jornada.Key);
                        table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten3).Padding(5).Text(jornada.Value.ToString());
                    }

                    table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten2).Padding(5).Text("Total de validações").Bold();
                    table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten2).Padding(5).Text(relatorio.TotalJornadasValidadas.ToString()).Bold();
                });
            });
        }

        private void ComporJornadasDetalhadas(IContainer container, RelatorioValidacaoLote relatorio)
        {
            var colaboradores = relatorio.TodasLinhas
                .Where(l => l.NaoSubordinadoHorario || l.Horarios.Count >= 2)
                .GroupBy(CriarChaveColaborador)
                .Select(g => new
                {
                    Principal = g.FirstOrDefault(l => !l.LinhaSabado) ?? g.First(),
                    Sabado = g.FirstOrDefault(l => l.LinhaSabado)
                })
                .Select(c => new
                {
                    Identificacao = c.Principal.IdentificacaoColaborador,
                    Nome = c.Principal.Nome ?? string.Empty,
                    Matricula = c.Principal.Matricula ?? string.Empty,
                    HorarioPrincipal = c.Principal.JornadaCompleta,
                    HorarioSabado = c.Sabado?.JornadaCompleta ?? string.Empty
                })
                .ToList();

            var grupos = colaboradores
                .GroupBy(c => c.HorarioPrincipal)
                .Select(g => new
                {
                    HorarioPrincipal = g.Key,
                    Colaboradores = g
                        .OrderBy(l => l.Nome)
                        .ThenBy(l => l.Matricula)
                        .ToList()
                })
                .OrderByDescending(g => g.Colaboradores.Count)
                .ThenBy(g => g.HorarioPrincipal)
                .ToList();

            container.Column(col =>
            {
                col.Item().Text("RELAÇÃO DETALHADA DE HORÁRIOS").FontSize(12).Bold();

                foreach (var grupo in grupos)
                {
                    col.Item().PaddingTop(8).Border(1).BorderColor(Colors.Grey.Lighten2).Padding(6).Column(groupCol =>
                    {
                        groupCol.Item().Text($"{grupo.HorarioPrincipal} - {grupo.Colaboradores.Count}")
                            .FontSize(10).Bold().FontColor(Colors.Blue.Darken2);

                        groupCol.Item().PaddingTop(4).Table(table =>
                        {
                            table.ColumnsDefinition(cols =>
                            {
                                cols.RelativeColumn(2);
                                cols.RelativeColumn(2);
                                cols.RelativeColumn(2);
                            });

                            table.Header(header =>
                            {
                                header.Cell().Background(Colors.Grey.Lighten2).Padding(4).Text("Matricula / Nome").Bold().FontSize(8);
                                header.Cell().Background(Colors.Grey.Lighten2).Padding(4).Text("Horario 1").Bold().FontSize(8);
                                header.Cell().Background(Colors.Grey.Lighten2).Padding(4).Text("Horario 2 (Sabado)").Bold().FontSize(8);
                            });

                            foreach (var colaborador in grupo.Colaboradores)
                            {
                                table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten3).Padding(4).Text(colaborador.Identificacao).FontSize(8);
                                table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten3).Padding(4).Text(colaborador.HorarioPrincipal).FontSize(8);
                                table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten3).Padding(4).Text(string.IsNullOrWhiteSpace(colaborador.HorarioSabado) ? "-" : colaborador.HorarioSabado).FontSize(8);
                            }
                        });
                    });
                }

                col.Item().PaddingTop(8).Text($"Total de validações - {relatorio.TotalJornadasValidadas}")
                    .FontSize(10).Bold();
            });
        }

        private static string CriarChaveColaborador(LinhaExcelValidacao linha)
        {
            return string.Join("|",
                (linha.Matricula ?? string.Empty).Trim().ToUpperInvariant(),
                (linha.Nome ?? string.Empty).Trim().ToUpperInvariant());
        }
    }
}
