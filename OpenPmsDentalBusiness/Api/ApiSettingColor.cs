// A setting that is a colour (docs/specs/api-practice-settings.md, section 3.1): the catalog's TextFormat "Color" says that a text is written #rrggbb.
// Checks and writes that text; the windows turn the three numbers into a colour to draw.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Globalization;
using System.Linq;

namespace OpenPmsDentalBusiness.Api {
	///<summary>A colour written #rrggbb.</summary>
	public static class ApiSettingColor {
		///<summary>The catalog's TextFormat of an entry that is a colour.</summary>
		public const string FormatName="Color";
		///<summary>What a wrong text is told, after the setting's name.</summary>
		public const string Problem="type a color as # and six digits from 0 to 9 and a to f, for example #1f4e79, or pick one.";

		///<summary>The three parts of a text # and six hexadecimal digits, in upper or lower case; false for any other.</summary>
		public static bool TryParse(string? text,out byte red,out byte green,out byte blue) {
			red=0;
			green=0;
			blue=0;
			text=(text??"").Trim();
			if(text.Length!=7 || text[0]!='#' || !text.Skip(1).All(char.IsAsciiHexDigit)) {
				return false;
			}
			red=byte.Parse(text.Substring(1,2),NumberStyles.AllowHexSpecifier,CultureInfo.InvariantCulture);
			green=byte.Parse(text.Substring(3,2),NumberStyles.AllowHexSpecifier,CultureInfo.InvariantCulture);
			blue=byte.Parse(text.Substring(5,2),NumberStyles.AllowHexSpecifier,CultureInfo.InvariantCulture);
			return true;
		}

		///<summary>The one form that is sent: #rrggbb in lower case.</summary>
		public static string Format(byte red,byte green,byte blue) {
			return "#"+red.ToString("x2",CultureInfo.InvariantCulture)+green.ToString("x2",CultureInfo.InvariantCulture)+blue.ToString("x2",CultureInfo.InvariantCulture);
		}

		///<summary>What is sent for a colour that was typed, in place of the stored text: the stored text where both are the same colour, so that another
		///case is no change; null for a text that is not a colour.</summary>
		public static string? Normalize(string text,string? textStored) {
			if(!TryParse(text,out byte red,out byte green,out byte blue)) {
				return null;
			}
			string normalized=Format(red,green,blue);
			if(textStored!=null && string.Equals(textStored,normalized,StringComparison.OrdinalIgnoreCase)) {
				return textStored;
			}
			return normalized;
		}
	}
}
