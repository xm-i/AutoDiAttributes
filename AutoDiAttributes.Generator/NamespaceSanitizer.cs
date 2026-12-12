using System.Runtime.CompilerServices;
using System.Text;

using Microsoft.CodeAnalysis.CSharp;

[assembly: InternalsVisibleTo("AutoDiAttributes.Generator.Tests")]

namespace AutoDiAttributes.Generator;

/// <summary>
/// アセンブリ名から、C# の名前空間として有効な文字列を作成します。
/// </summary>
internal static class NamespaceSanitizer {
	/// <summary>
	/// アセンブリ名が空の場合に使う名前空間です。
	/// </summary>
	private const string DefaultNamespace = "GeneratedDI";

	/// <summary>
	/// アセンブリ名を名前空間として有効な文字列に変換します。
	/// </summary>
	/// <remarks>
	/// 識別子に使えない文字は <c>_</c> に置き換えます。各セグメントの先頭が数字の場合も <c>_</c> に置き換え、
	/// セグメントが C# のキーワードと一致する場合は <c>@</c> を前に付けます。
	/// </remarks>
	/// <param name="name">アセンブリ名。</param>
	/// <returns>名前空間。</returns>
	public static string SanitizeNamespace(string? name) {
		if (string.IsNullOrEmpty(name)) {
			return DefaultNamespace;
		}

		var sb = new StringBuilder(name!.Length + 4);
		var segmentStart = true;
		for (var i = 0; i < name.Length; i++) {
			var c = name[i];
			if (c == '.' && !segmentStart && i < name.Length - 1) {
				// 先頭・末尾・連続するドットはセグメントを区切れないため、下の分岐で '_' に置き換える
				AppendKeywordEscape(sb);
				sb.Append('.');
				segmentStart = true;
				continue;
			}

			if (segmentStart) {
				sb.Append(char.IsLetter(c) || c == '_' ? c : '_');
			} else {
				sb.Append(char.IsLetterOrDigit(c) || c == '_' ? c : '_');
			}
			segmentStart = false;
		}
		AppendKeywordEscape(sb);
		return sb.ToString();
	}

	/// <summary>
	/// 直前のセグメントが C# のキーワードであれば、その先頭に <c>@</c> を挿入します。
	/// </summary>
	/// <param name="sb">組み立て中の名前空間。</param>
	private static void AppendKeywordEscape(StringBuilder sb) {
		var start = sb.Length;
		while (start > 0 && sb[start - 1] != '.') {
			start--;
		}
		var segment = sb.ToString(start, sb.Length - start);
		if (SyntaxFacts.GetKeywordKind(segment) != SyntaxKind.None) {
			sb.Insert(start, '@');
		}
	}
}