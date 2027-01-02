// The lines of what an eForm names and the practice's list of allergies or problems lacks, for the user who saved the form and for the Audit Trail (docs/port-notes/MA-ROUTE-FORMS.md, "What follows a save").
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable

namespace OpenPmsDentalBusiness {
	///<summary>Each is a whole line, or the start of one that ends with the name.</summary>
	public sealed class EFormUnlistedTexts {
		public static EFormUnlistedTexts Allergies { get; }=new EFormUnlistedTexts("Allergy",EFormImport.GetAllergyNotImportedText(""),EFormImport.GetAllergiesNotStoppedText());
		public static EFormUnlistedTexts Problems { get; }=new EFormUnlistedTexts("Problem",EFormImport.GetProblemNotImportedText(""),EFormImport.GetProblemsNotStoppedText());

		private EFormUnlistedTexts(string kind,string unwanted,string notStopped) {
			AddedAsOther=kind+" added as Other, to be put under its right name: ";
			NoOther=kind+" not imported (the list has neither this name nor \"Other\"): ";
			OtherUnsaid=kind+" not imported (the form says \"Other\" and not which)";
			Unwanted=unwanted;
			NotStopped=notStopped;
		}

		///<summary>It is in the chart, in the patient's words, and waits for a person all the same.</summary>
		public string AddedAsOther { get; }
		public string NoOther { get; }
		public string OtherUnsaid { get; }
		///<summary>The practice does not want "Other" (EFormImportAllergiesAsOther, EFormImportProblemsAsOther).</summary>
		public string Unwanted { get; }
		public string NotStopped { get; }
	}
}
