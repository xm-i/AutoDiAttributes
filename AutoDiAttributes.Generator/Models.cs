using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace AutoDiAttributes.Generator;

/// <summary>
/// ジェネレーター内部で扱う DI ライフタイムです。
/// </summary>
/// <remarks>
/// ジェネレーターは属性ライブラリを参照できないため、<c>AutoDiAttributes.InjectServiceLifetime</c> と同じ値を手動で定義しています。
/// 値を変更する場合は両方を合わせて変更してください。
/// </remarks>
internal enum Lifetime {
	/// <summary>Transient。</summary>
	Transient = 0,

	/// <summary>Scoped。</summary>
	Scoped = 1,

	/// <summary>Singleton。</summary>
	Singleton = 2
}

/// <summary>
/// 生成コードに出力する 1 件分の DI 登録です。
/// </summary>
/// <param name="ServiceType">完全修飾したサービス型名。オープンジェネリックの場合は <c>global::N.IRepo&lt;&gt;</c> の形式。</param>
/// <param name="ImplType">完全修飾した実装型名。オープンジェネリックの場合は <c>global::N.Repo&lt;&gt;</c> の形式。</param>
/// <param name="Lifetime">DI ライフタイム。</param>
/// <param name="IsOpenGeneric">オープンジェネリック登録かどうか。<see langword="true"/> の場合は <c>typeof</c> を使う形で出力します。</param>
internal readonly record struct ServiceRegistration(string ServiceType, string ImplType, Lifetime Lifetime, bool IsOpenGeneric);

/// <summary>
/// 構文ツリーへの参照を持たない、キャッシュ可能な位置情報です。
/// </summary>
/// <param name="FilePath">ファイルパス。</param>
/// <param name="TextSpan">テキスト上の範囲。</param>
/// <param name="LineSpan">行・列の範囲。</param>
internal readonly record struct LocationInfo(string FilePath, TextSpan TextSpan, LinePositionSpan LineSpan) {
	/// <summary>
	/// <see cref="Location"/> から位置情報を作成します。
	/// </summary>
	/// <param name="location">元の位置。</param>
	/// <returns>ソース上の位置であれば位置情報、それ以外は <see langword="null"/>。</returns>
	public static LocationInfo? From(Location? location) {
		if (location is null || location.SourceTree is null) {
			return null;
		}
		return new(location.SourceTree.FilePath, location.SourceSpan, location.GetLineSpan().Span);
	}

	/// <summary>
	/// <see cref="Location"/> に戻します。
	/// </summary>
	/// <returns>位置。</returns>
	public Location ToLocation() {
		return Location.Create(this.FilePath, this.TextSpan, this.LineSpan);
	}
}

/// <summary>
/// 報告予定の診断をキャッシュ可能な形で保持します。
/// </summary>
/// <param name="Descriptor">診断の定義。</param>
/// <param name="Location">報告位置。</param>
/// <param name="MessageArgs">メッセージの書式引数。</param>
internal sealed record DiagnosticInfo(DiagnosticDescriptor Descriptor, LocationInfo? Location, EquatableArray<string> MessageArgs) {
	/// <summary>
	/// <see cref="Diagnostic"/> を作成します。
	/// </summary>
	/// <returns>診断。</returns>
	public Diagnostic ToDiagnostic() {
		return Diagnostic.Create(this.Descriptor, this.Location?.ToLocation(), [.. this.MessageArgs]);
	}
}

/// <summary>
/// <c>InjectAttribute</c> が付与された 1 つの型を解析した結果です。
/// </summary>
/// <param name="Registrations">生成する DI 登録。</param>
/// <param name="Diagnostics">報告する診断。</param>
internal sealed record TypeAnalysisResult(EquatableArray<ServiceRegistration> Registrations, EquatableArray<DiagnosticInfo> Diagnostics);