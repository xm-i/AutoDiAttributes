using Microsoft.CodeAnalysis;

namespace AutoDiAttributes.Generator;

/// <summary>
/// ジェネレーターが報告する診断の定義です。
/// </summary>
internal static class DiagnosticDescriptors {
	/// <summary>
	/// 診断のカテゴリです。
	/// </summary>
	private const string Category = "AutoDiAttributes";

	/// <summary>
	/// ADI001: 実装クラスがサービス型を実装・継承していません。
	/// </summary>
	public static readonly DiagnosticDescriptor ServiceTypeNotImplemented = new(
		id: "ADI001",
		title: "実装クラスがサービス型を実装していません",
		messageFormat: "'{0}' は '{1}' を実装・継承していないため、サービス型として登録できません",
		category: Category,
		defaultSeverity: DiagnosticSeverity.Error,
		isEnabledByDefault: true);

	/// <summary>
	/// ADI002: ライフタイムの値が不正です。
	/// </summary>
	public static readonly DiagnosticDescriptor InvalidLifetime = new(
		id: "ADI002",
		title: "ライフタイムの値が不正です",
		messageFormat: "'{0}' に指定されたライフタイム '{1}' は不正です。Transient / Scoped / Singleton のいずれかを指定してください",
		category: Category,
		defaultSeverity: DiagnosticSeverity.Error,
		isEnabledByDefault: true);

	/// <summary>
	/// ADI003: インスタンス化できない型（static / abstract）です。
	/// </summary>
	public static readonly DiagnosticDescriptor NotInstantiable = new(
		id: "ADI003",
		title: "インスタンス化できない型は登録できません",
		messageFormat: "'{0}' は {1} クラスのため、DI の実装型として登録できません",
		category: Category,
		defaultSeverity: DiagnosticSeverity.Error,
		isEnabledByDefault: true);

	/// <summary>
	/// ADI004: 生成コードからアクセスできない型です。
	/// </summary>
	public static readonly DiagnosticDescriptor Inaccessible = new(
		id: "ADI004",
		title: "生成コードからアクセスできない型は登録できません",
		messageFormat: "'{0}' は生成コードからアクセスできません。public または internal にしてください",
		category: Category,
		defaultSeverity: DiagnosticSeverity.Error,
		isEnabledByDefault: true);

	/// <summary>
	/// ADI005: サービス型に指定できない型です。
	/// </summary>
	public static readonly DiagnosticDescriptor InvalidServiceType = new(
		id: "ADI005",
		title: "サービス型に指定できない型です",
		messageFormat: "'{0}' はサービス型に指定できません。クラスまたはインターフェイスを指定してください",
		category: Category,
		defaultSeverity: DiagnosticSeverity.Error,
		isEnabledByDefault: true);

	/// <summary>
	/// ADI006: ジェネリック型の組み合わせが不正です。
	/// </summary>
	public static readonly DiagnosticDescriptor GenericMismatch = new(
		id: "ADI006",
		title: "ジェネリック型の組み合わせが不正です",
		messageFormat: "'{0}' をサービス型 '{1}' で登録できません。ジェネリックな実装型には、型パラメーターを同じ順序で受け取るオープンジェネリック型（例: typeof(IRepository<>)）を指定してください",
		category: Category,
		defaultSeverity: DiagnosticSeverity.Error,
		isEnabledByDefault: true);

	/// <summary>
	/// ADI007: Microsoft.Extensions.DependencyInjection.Abstractions が参照されていません。
	/// </summary>
	public static readonly DiagnosticDescriptor DependencyInjectionNotReferenced = new(
		id: "ADI007",
		title: "Microsoft.Extensions.DependencyInjection.Abstractions が参照されていません",
		messageFormat: "InjectAttribute が使われていますが、Microsoft.Extensions.DependencyInjection.Abstractions が参照されていないため DI 登録コードを生成できません",
		category: Category,
		defaultSeverity: DiagnosticSeverity.Error,
		isEnabledByDefault: true);
}