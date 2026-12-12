namespace AutoDiAttributes;

/// <summary>
/// 付与したクラスを、ソースジェネレーターが生成する <c>AddGeneratedServices()</c> で
/// <c>IServiceCollection</c> へ自動登録することを指定する属性です。
/// </summary>
/// <remarks>
/// 同一クラスに複数付与でき、1 つの実装を複数のサービス型で登録できます。
/// </remarks>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = true)]
public sealed class InjectAttribute : Attribute {
	/// <summary>
	/// 登録時の DI ライフタイムを取得します。
	/// </summary>
	public InjectServiceLifetime Lifetime {
		get;
	}

	/// <summary>
	/// 登録時のサービス型を取得します。<see langword="null"/> の場合は実装クラス自身がサービス型になります。
	/// </summary>
	public Type? ServiceType {
		get;
	}

	/// <summary>
	/// 実装クラス自身をサービス型として登録する属性を初期化します。
	/// </summary>
	/// <param name="lifetime">DI ライフタイム。</param>
	public InjectAttribute(InjectServiceLifetime lifetime) {
		this.Lifetime = lifetime;
	}

	/// <summary>
	/// 指定したサービス型で登録する属性を初期化します。
	/// </summary>
	/// <param name="lifetime">DI ライフタイム。</param>
	/// <param name="serviceType">
	/// 登録時のサービス型（インターフェイス / 基底クラス）。
	/// 実装クラスがジェネリック型の場合は <c>typeof(IRepository&lt;&gt;)</c> のようなオープンジェネリック型を指定します。
	/// </param>
	public InjectAttribute(InjectServiceLifetime lifetime, Type serviceType) {
		this.Lifetime = lifetime;
		this.ServiceType = serviceType;
	}
}