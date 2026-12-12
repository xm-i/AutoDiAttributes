namespace AutoDiAttributes;

/// <summary>
/// <see cref="InjectAttribute"/> で指定する DI ライフタイムです。
/// </summary>
/// <remarks>
/// 属性ライブラリを DI フレームワークに依存させないため、
/// <c>Microsoft.Extensions.DependencyInjection.ServiceLifetime</c> とは別に定義しています。
/// </remarks>
public enum InjectServiceLifetime {
	/// <summary>
	/// 要求のたびに新しいインスタンスを生成します。
	/// </summary>
	Transient = 0,

	/// <summary>
	/// スコープごとに 1 つのインスタンスを共有します。
	/// </summary>
	Scoped = 1,

	/// <summary>
	/// アプリケーション全体で 1 つのインスタンスを共有します。
	/// </summary>
	Singleton = 2
}