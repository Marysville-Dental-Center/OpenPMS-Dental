// PARITY-WEB (docs/specs/parity-web.md, section 7): whose signature a signature box of an eForm takes. The server decides it by the box's Reportable Name, and the endings stand here once for the program. Every other
// box is the patient's to sign.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenPmsDentalBusiness {
	///<summary>No database and no window.</summary>
	public static class EFormSignatureRules {
		///<summary>A signature box whose Reportable Name ends so is signed by the practice: shown and taken only with staff present.</summary>
		private static readonly string[] _arrayEndings=new[] { "_dentist_signature","_witness_signature","_staff_signature" };

		public static bool IsPractices(string? reportableName) {
			return _arrayEndings.Any(x => (reportableName??"").Trim().EndsWith(x,StringComparison.OrdinalIgnoreCase));
		}

		///<summary>"_dentist_signature, _witness_signature or _staff_signature".</summary>
		public static string GetEndingsText() {
			return string.Join(", ",_arrayEndings.SkipLast(1))+" "+Lans.g("EFormSignatureRules","or")+" "+_arrayEndings[^1];
		}

		///<summary>What tells the boxes of a layout apart, to see whether anything about them changed: how many there are, and the name of each.</summary>
		public static string GetBoxes(IEnumerable<EFormField> enumerableEFormFields) {
			return string.Join("|",enumerableEFormFields.Where(x => x.FieldType==EnumEFormFieldType.SigBox && !x.IsDeleted).Select(x => x.EFormFieldDefNum+":"+x.ReportableName));
		}

		///<summary>What is said as a layout is saved; "" when nothing is to be said: fewer than two boxes, one of them the practice's, or nothing about them changed since boxesOld (GetBoxes).</summary>
		public static string GetWarning(IReadOnlyList<EFormField> listEFormFields,string boxesOld) {
			List<EFormField> listBoxes=listEFormFields.Where(x => x.FieldType==EnumEFormFieldType.SigBox && !x.IsDeleted).ToList();
			if(listBoxes.Count<2 || listBoxes.Any(x => IsPractices(x.ReportableName)) || GetBoxes(listEFormFields)==boxesOld) {
				return "";
			}
			return Lans.g("EFormSignatureRules","Two or more signature boxes, and none is the practice's: the patient will be asked to sign all of them.")+"\r\n\r\n"
				+Lans.g("EFormSignatureRules","If the practice signs one of them, double-click that box and give it a Reportable Name that ends in")+" "+GetEndingsText()+".";
		}
	}
}
