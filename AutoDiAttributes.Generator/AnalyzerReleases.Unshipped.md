; Unshipped analyzer release
; https://github.com/dotnet/roslyn/blob/main/src/RoslynAnalyzers/Microsoft.CodeAnalysis.Analyzers/ReleaseTrackingAnalyzers.Help.md

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|-------
ADI001 | AutoDiAttributes | Error | 実装クラスがサービス型を実装していない
ADI002 | AutoDiAttributes | Error | ライフタイムの値が不正
ADI003 | AutoDiAttributes | Error | static / abstract クラス
ADI004 | AutoDiAttributes | Error | 生成コードからアクセスできない型
ADI005 | AutoDiAttributes | Error | サービス型に指定できない型
ADI006 | AutoDiAttributes | Error | ジェネリック型の組み合わせが不正
ADI007 | AutoDiAttributes | Error | Microsoft.Extensions.DependencyInjection.Abstractions が参照されていない
