// READS-FILES (docs/specs/api-practice-files.md): the pictures of a sheet's Image fields through the OpenPMS API: all of them are fetched before the sheet is drawn, and drawing takes them from
// memory. Null everywhere: the program opens the SheetImages folder itself.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using OpenPmsDentalBusiness.Api.ImagesArea;

namespace OpenPmsDentalBusiness {
	public static class SheetPictures {
		///<summary>Built into the program.</summary>
		public const string PatientInfo="Patient Info.gif";

		///<summary>For the paper, the PDF and the heights: a clinic's own picture goes before the practice's of the same name.</summary>
		public static void Load(Sheet sheet) {
			if(PracticeFiles.IsOn()) {
				PracticeFiles.Load(PracticeFolder.SheetImages,sheet.SheetFields.Where(x => IsStored(x.FieldType,x.FieldName)).Select(x => x.FieldName).ToList(),GetClinicNum());
			}
		}

		///<summary>For the setup, which shows the practice's own.</summary>
		public static void Load(SheetDef sheetDef) {
			if(PracticeFiles.IsOn()) {
				PracticeFiles.Load(PracticeFolder.SheetImages,sheetDef.SheetFieldDefs.Where(x => IsStored(x.FieldType,x.FieldName)).Select(x => x.FieldName).ToList());
			}
		}

		///<summary>As Load(Sheet) fetched it.</summary>
		public static StoredPracticeFile? Find(SheetField sheetField) {
			return IsStored(sheetField.FieldType,sheetField.FieldName) ? PracticeFiles.Find(PracticeFolder.SheetImages,sheetField.FieldName,GetClinicNum()) : null;
		}

		///<summary>Around the reading of the images of a patient that are on a sheet: through the OpenPMS API they are asked for as the sheet's, for somebody who need not have the Images module. Null, which
		///using takes, while the program reads its own database and folder.</summary>
		public static IDisposable? UsePatImages(Sheet sheet) {
			return ImageFiles.IsOn && sheet.PatNum>0 && ImageAccess.Current==null ? ImageAccess.Use(new ImageAccess(ImageChosenFor.Sheet,sheet.PatNum,sheet.SheetNum)) : null;
		}

		private static bool IsStored(SheetFieldType sheetFieldType,string fieldName) {
			return sheetFieldType==SheetFieldType.Image && fieldName!=PatientInfo;
		}

		private static long GetClinicNum() {
			return PrefC.HasClinicsEnabled && Clinics.ClinicNum>0 ? Clinics.ClinicNum : 0;
		}
	}
}
