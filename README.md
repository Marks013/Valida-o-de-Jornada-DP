# Validador de Jornada DP

Sistema desktop para validação de jornadas de trabalho conforme CLT, desenvolvido em WPF no .NET 10 LTS.

## 📋 Visão Geral

Aplicativo Windows que valida horários de trabalho, calcula duração, intervalos, interjornada e jornadas semanais e mensais. Inclui jornadas de 04:00, 05:50, 07:20, 08:00 e 08:24, com modo especial de sábado para 08:00 (44h semanais).

## 🏗️ Arquitetura

```
ValidadorJornada/
├── build/
│   ├── build_full.bat      # Build completo
│   ├── build_patch.bat     # Build incremental
│   ├── create_patch.ps1    # Gerador de patches
│   ├── build_release.ps1  # Publicação, testes e montagem do instalador
│   └── sign.ps1            # Assinatura digital
│
├── src/ValidadorJornada/
│   ├── Views/              # XAML + Code-behind
│   │   ├── MainWindow.xaml
│   │   ├── HistoricoWindow.xaml
│   │   ├── ConfigCodigoWindow.xaml
│   │   ├── ValidacaoLoteWindow.xaml      # [NOVO] Validação em lote
│   │   └── ExportDialog.xaml             # [NOVO] Exportação PDF
│   │
│   ├── ViewModels/         # MVVM Pattern
│   │   ├── MainViewModel.cs
│   │   ├── ValidacaoLoteViewModel.cs     # [NOVO]
│   │   ├── RelayCommand.cs
│   │   └── AsyncCommand.cs
│   │
│   ├── Core/
│   │   ├── Services/
│   │   │   ├── JornadaValidator.cs
│   │   │   ├── ValidacaoLoteService.cs           # [NOVO] Validação Excel
│   │   │   ├── ExcelValidatorService.cs          # [NOVO] Processamento Excel
│   │   │   ├── ValidacaoLoteJornadaValidator.cs  # [NOVO] Validador batch
│   │   │   ├── ExportService.cs                  # [NOVO] Exportação PDF
│   │   │   ├── CodigoService.cs
│   │   │   ├── ConfigService.cs
│   │   │   ├── HistoricoService.cs
│   │   │   └── SettingsService.cs
│   │   │
│   │   ├── Models/
│   │   │   ├── ValidationResult.cs
│   │   │   ├── Jornada.cs
│   │   │   ├── JornadaConfig.cs
│   │   │   ├── RelatorioValidacaoLote.cs    # [NOVO]
│   │   │   └── LinhaExcelValidacao.cs       # [NOVO]
│   │   │
│   │   └── Helpers/
│   │       ├── TimeHelper.cs
│   │       ├── HorarioFormatter.cs
│   │       ├── HorarioNormalizer.cs         # [NOVO]
│   │       ├── InputValidator.cs
│   │       ├── JsonFileHelper.cs            # [NOVO]
│   │       ├── ExcelHelper.cs
│   │       ├── ExcelLoteHelper.cs           # [NOVO]
│   │       └── PdfHelper.cs                 # [NOVO]
│   │
│   ├── Converters/
│   │   └── Converters.cs
│   │
│   ├── Resources/
│   │   ├── config.json
│   │   └── icon.ico
│   │
│   ├── App.xaml
│   └── ValidadorJornada.csproj
│
└── %AppData%/ValidadorJornada/
    ├── codigos.json
    ├── historico.json
    ├── settings.json
    └── logs/
        ├── export.log              # [NOVO]
        └── export_errors.log       # [NOVO]
```

## ⚙️ Funcionalidades

### 1. Validação Individual
- **Simples (2 horários)**: Jornadas sem intervalo (4h)
- **Com intervalo (4 horários)**: Jornadas 05:50, 07:20, 08:00 e 08:24
- **Validações automáticas**:
  - Ordem cronológica
  - Limite diário (10h)
  - Intervalo mínimo/máximo
  - Período máximo entre entrada/saída

### 2. Validação em Lote **[NOVO]**
- **Importação**: Planilhas Excel (.xlsx, .xls). O formato .xlsx recebe cores e a aba de erros. O formato .xls preserva o arquivo original e permite exportar o relatório em PDF.
- **Processamento assíncrono**: Barra de progresso em tempo real
- **Validações configuráveis**:
  - Períodos
  - Jornada completa
  - Intervalos
  - Horários agrupados
- **Colorização automática**: 
  - Verde (válido)
  - Vermelho (erro)
- **Aba de erros**: Geração automática com detalhes
- **Relatório PDF**: Estatísticas e análise detalhada

### 3. Exportação para PDF **[NOVO]**
- **Jornadas individuais**: Relatórios separados por colaborador
- **Campos editáveis**:
  - Matrícula
  - Nome
  - Cargo
  - Data de alteração
- **Modos**:
  - Data única (todas jornadas mesma data)
  - Datas individuais (data específica por jornada)
- **Salvamento**: Área de Trabalho
- **Abertura automática**: Opcional após geração

### 4. Interjornada (11h)
- Valida descanso mínimo entre jornadas
- Suporta virada de dia
- Modo especial sábado: 8h (Seg-Sex) + 4h (Sáb) = 44h semanais

### 5. Sistema de Códigos
- **Importação**: Excel, CSV, JSON
- **Formato Excel**: Coluna A (código) | Coluna B (horários)
- **Formato CSV**: `codigo,horarios` (separadores: `,` `;` `\t`)
- **Associação automática**: Busca código ao validar

### 6. Histórico
- Últimas 100 validações
- Expiração 30 dias
- Listagem completa + últimas 5 na tela principal
- **Exportação múltipla**: Selecionar várias jornadas para PDF

### 7. Configurações
- Auto-formatação de horários (`0800` → `08:00`)
- Aba **Regras e jornadas** para ativar, desativar, cadastrar e editar jornadas e limites.
- As regras salvas valem para a validação individual e em lote. As opções de cada lote continuam disponíveis.
- A aba **Banco de códigos** concentra a configuração e a importação dos códigos.
- As preferências ficam em `%AppData%\ValidadorJornada`.

## 🔧 Tecnologias

### Runtime
- **.NET 10 LTS**
- **WPF** (Windows Presentation Foundation)
- **MVVM Pattern**

### Compatibilidade

- Um único instalador detecta a arquitetura do Windows e inclui o aplicativo e o .NET Desktop Runtime correspondentes.
- Instalação x64 no Windows x64 e no Windows 11 Arm64 com emulação x64. Instalação x86 nas edições de 32 bits do Windows 10.
- Requer Windows 10 build 17763 ou posterior. Isso inclui o Windows 10 22H2 e o Windows 11 26H2. O suporte da Microsoft depende da edição e do ciclo de manutenção do Windows.
- A instalação contém somente as pastas `Resources` (regras padrão) e `pt-BR` (textos do WPF). Ao atualizar, o instalador remove as pastas de outros idiomas e a `LatoFont` das versões anteriores.
- Para migrar da versão 5.1.x, use o instalador completo. Ele mantém o histórico, o banco de códigos e as regras já salvas.
- Na desinstalação interativa, é possível escolher separadamente a remoção da planilha `Banco Horario.xlsx` e a dos dados do usuário (histórico, códigos e configurações). A desinstalação silenciosa remove a planilha da pasta de instalação e preserva os dados do perfil.

### Dependências NuGet
```xml
<PackageReference Include="ExcelDataReader" Version="3.6.0" />
<PackageReference Include="ExcelDataReader.DataSet" Version="3.6.0" />
    <PackageReference Include="QuestPDF" Version="2024.3.10" ExcludeAssets="build;buildTransitive" />
    <PackageReference Include="EPPlus" Version="7.5.4" />
```

## 🚀 Build

### Requisitos
- .NET 10 SDK
- PowerShell 5.1+
- Inno Setup 6.3 ou posterior para gerar o instalador

O build completo e o patch usam o Obfuscar 3.0.2 em `build/.tools/obfuscar/`. Em outra cópia do projeto, instale a ferramenta na raiz com `dotnet tool install Obfuscar.GlobalTool --tool-path build/.tools/obfuscar --version 3.0.2`.

Defina a variável de ambiente `VALIDADOR_JORNADA_INSTALL_PASSWORD` apenas no ambiente que vai gerar os instaladores protegidos. Use a mesma senha no instalador completo e no patch. Para gerar o instalador completo sem senha, use `build\build_full.bat -SemSenha`.

### Build Completo

No Explorador de Arquivos, abra `build.bat` na pasta do projeto ou `build_full.bat` na subpasta `build`. A janela fica aberta para mostrar o resultado, e o log é salvo em `releases/Logs/`.

Os dois arquivos solicitam a senha do instalador quando ela ainda não está definida. O build completo termina após gravar o instalador em `releases/Output/`.

Para gerar apenas os executáveis pelo terminal, use:

```batch
build\build_full.bat -SkipInstaller
```

### Build Patch (Incremental)
```batch
cd build
build_patch.bat
```

O build publica e confere os executáveis, o runtime e a biblioteca nativa de PDF para `win-x64` e `win-x86`. O script de patch exige que a base e o destino usem a mesma linha do .NET. Ao migrar para outra linha do .NET, gere um instalador completo.

**Saída**:
- `releases/{version}/x64/` e `releases/{version}/x86/` - Builds completos
- `releases/patch_{version}/` - Patch incremental
- `releases/Output/` - Instaladores

Execute `build\build_test.bat` para rodar os testes. A validação no GitHub roda a suíte e gera PDFs com processos x64 e x86 antes da distribuição.

## 📝 Configuração

Abra **Configurações → Regras e jornadas** e salve as alterações. Uma duração ativa identifica uma única jornada. Os limites individuais de trecho e janela são opcionais e, quando vazios, seguem os limites gerais. Janela total é o tempo entre a primeira entrada e a última saída, incluindo o intervalo.

A jornada de 08:24 vem ativa para dias úteis, com intervalo de 01:00 a 02:00, trecho máximo de 04:30 e janela de até 10:24. Para permitir essa jornada em um sábado identificado no lote, marque **Sáb. no lote**. Teste com `07:50 11:44 13:00 17:30`.

### Configuração distribuída
```json
{
  "jornadas": [
    {
      "duracaoMinutos": 240,
      "nome": "Jornada Parcial 04:00",
      "horasSemanais": 24,
      "horasMensais": 120,
      "intervaloMin": 0,
      "intervaloMax": 0,
      "diasValidos": ["util", "sabado"]
    },
    {
      "duracaoMinutos": 350,
      "nome": "Jornada Reduzida 05:50",
      "horasSemanais": 35,
      "horasMensais": 175,
      "intervaloMin": 15,
      "intervaloMax": 120,
      "diasValidos": ["util"]
    },
    {
      "duracaoMinutos": 440,
      "nome": "Jornada de 07:20",
      "horasSemanais": 44,
      "horasMensais": 220,
      "intervaloMin": 60,
      "intervaloMax": 120,
      "diasValidos": ["util", "sabado"]
    },
    {
      "duracaoMinutos": 480,
      "nome": "Jornada de 08:00",
      "horasSemanais": 44,
      "horasMensais": 220,
      "intervaloMin": 60,
      "intervaloMax": 120,
      "diasValidos": ["util"]
    },
    {
      "duracaoMinutos": 504,
      "nome": "Jornada de 08:24",
      "aceitaSabado": false,
      "horasSemanais": 42,
      "horasMensais": 210,
      "intervaloMin": 60,
      "intervaloMax": 120,
      "periodoMaximoSemIntervaloMinutos": 270,
      "periodoMaximoTotalMinutos": 624,
      "diasValidos": ["util"]
    }
  ],
  "periodoMaximoHoras": 10.0
}
```

## 💾 Dados Persistidos

**Localização**: `%AppData%\ValidadorJornada\`

- `codigos.json`: Mapeamento horários → códigos
- `historico.json`: Últimas 100 validações
- `settings.json`: Preferências do usuário
- `regras-jornadas.json`: Regras e jornadas salvas na aba de configuração
- `logs/export.log`: Logs de exportação
- `logs/export_errors.log`: Erros de exportação

## 🎯 Fluxo de Uso

### Validação Individual
1. Digite horários: `08:00 12:00 13:00 17:00`
2. Auto-formatação (opcional): `0800 1200` → `08:00 12:00`
3. Validação: Enter ou botão ⟳
4. Resultado: ✅/⚠️ com detalhes
5. Código: Exibido se configurado
6. Histórico: Salvo automaticamente

### Validação em Lote
1. Menu **Ferramentas** → **Validação em Lote**
2. Selecionar arquivo Excel
3. Configurar validações (períodos, jornada, intervalos)
4. Clicar **Validar**
5. Aguardar processamento (barra de progresso)
6. Verificar resultados (cores e aba de erros)
7. Opcional: Gerar relatório PDF

### Exportação PDF
1. Selecionar jornadas no histórico (Ctrl+clique múltiplo)
2. Botão **Exportar PDF**
3. Escolher modo (data única/individual)
4. Preencher campos (matrícula, nome, cargo)
5. Clicar **Gerar PDF**
6. Arquivo salvo na Área de Trabalho
7. Opcional: Abrir automaticamente

## 🔒 Segurança

- Validação de entrada (apenas `0-9`, `:`, espaço)
- Sanitização de paste
- Backup automático em corrupção
- Lock em operações concorrentes
- Validação SHA256 em patches

## 📦 Sistema de Patches

### Estrutura
```
releases/
├── 4.1.0/              # Build base
│   ├── *.exe, *.dll
│   └── checksums.sha256
├── patch_4.1.1/        # Patch incremental
│   ├── files/
│   ├── manifest.json
│   └── checksums.sha256
└── Output/
    ├── ValidadorJornada_Setup_4.1.1.exe
    └── ValidadorJornada_Patch_4.1.1.exe
```

### Manifest (patch)
```json
{
  "version": "4.1.1",
  "baseVersion": "4.1.0",
  "files": [
    {
      "path": "ValidadorJornada.exe",
      "size": 245760,
      "hash": "abc123...",
      "action": "update"
    }
  ],
  "newDependencies": ["QuestPDF.dll"],
  "removedFiles": []
}
```

### Garantias
- ✅ Validação SHA256
- ✅ Backup automático
- ✅ Rollback em falha
- ✅ Smoke test pós-instalação
- ✅ Verificação versão base

## 📊 Jornadas Suportadas

| Duração | Nome | Semanal | Mensal | Intervalo | Dias |
|---------|------|---------|--------|-----------|------|
| 04:00 | Parcial | 24h | 120h | Sem intervalo | Útil/Sáb |
| 05:50 | Reduzida | 35h | 175h | 15-120 min | Útil |
| 07:20 | Normal | 44h | 220h | 60-120 min | Útil/Sáb |
| 08:00 | Completa | 44h | 220h | 60-120 min | Útil |
| 08:24 | Jornada de 08:24 | 42h | 210h | 60-120 min | Útil |

## 📈 Regras de Validação

### Interjornada
- **Mínimo**: 11 horas consecutivas
- **Cálculo**: Fim jornada anterior → início próxima
- **Virada de dia**: Automática

### Períodos
- **Máximo diário padrão**: 10 horas trabalhadas
- **Período contínuo padrão**: 4 horas sem intervalo. A jornada de 08:24 permite 04:30 por trecho.
- **Janela padrão**: 10 horas. A jornada de 08:24 permite 10:24 incluindo o intervalo.
- **Intervalo mínimo**: 15-60 min (conforme jornada)
- **Intervalo máximo**: 120 min

### Formato de Entrada
- **Válido**: `08:00`, `0800`, `8:00`, `800`
- **Auto-formatação**: Converte para `HH:MM`
- **Separador**: Espaço

## 🔄 Histórico e Cache

### Histórico
- Capacidade: 100 registros
- Expiração: 30 dias
- Ordenação: Mais recentes primeiro
- Duplicatas: Removidas automaticamente

### Cache
- Códigos: Em memória após primeira leitura
- Configurações: Carregadas uma vez
- Invalidação: Automática após importação

## 🛠️ Manutenção

### Backup Automático
```
%AppData%\ValidadorJornada\
├── codigos.json.corrupted_20250108120000.bak
└── historico.json.corrupted_20250108120000.bak
```

### Logs
```
%AppData%\ValidadorJornada\
├── errors.log              # Erros gerais
├── logs/export.log         # Exportações
└── logs/export_errors.log  # Erros de exportação
```

### Rollback Manual
O patch instala o utilitário na pasta do aplicativo e cria o backup ao lado dela. Feche o Validador e execute:
```powershell
.\RollbackHelper.ps1
```

## 🐛 Troubleshooting

**Erro: ".NET SDK não encontrado"**
→ Instalar o SDK .NET 10 para compilar o projeto

**Erro: "Arquivo corrompido"**
→ Verificar backup `.corrupted_*.bak`

**Código não aparece**
→ Verificar formato do arquivo

**Interjornada não valida**
→ Ativar checkbox "Validar Interjornada"

**Validação lote trava**
→ Verificar se Excel está aberto

**PDF não abre**
→ Instalar leitor PDF (Adobe Reader)

**Exportação falha**
→ Verificar permissões Área de Trabalho

---

**Versão**: 5.2.1
**Autor**: Samuel Fernandes - DP  
**Data**: Outubro 2025  
**Licença**: Uso interno
