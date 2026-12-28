// PII-MASK (docs/specs/private-fields-on-screens.md): a patient's birth date or Social Security number on a screen, masked by the rule of Patients.FieldMask, and shown by View.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using OpenPmsDentalBusiness.Api.PatientsArea;

namespace OpenPmsDentalBusiness {
	///<summary>One value of one patient on one screen. The whole value stays in TextFull for paper and files, and for saving: what is masked is only Text.</summary>
	public sealed class PatientFieldShown {
		private readonly long _patNum;
		private readonly PatientImports.FieldViewPlace _fieldViewPlace;
		private readonly string _textMasked;

		private PatientFieldShown(long patNum,bool isSsn,string textFull,string textMasked,bool isHidden,PatientImports.FieldViewPlace fieldViewPlace) {
			_patNum=patNum;
			_fieldViewPlace=fieldViewPlace;
			_textMasked=textMasked;
			IsSsn=isSsn;
			TextFull=textFull;
			IsHidden=isHidden && textMasked!=textFull;//nothing to hide when there is no value
		}

		public bool IsSsn { get; }
		public string TextFull { get; }
		public bool IsHidden { get; private set; }
		public string Text => IsHidden ? _textMasked : TextFull;
		///<summary>View is there: the value is masked, and the user has the right to see it (the preference masks it for everybody). Without a patient there is none, as each look is
		///written to the patient's Audit Trail.</summary>
		public bool CanView => IsHidden && _patNum>0 && Security.IsAuthorized(IsSsn ? EnumPermType.PatientSSNView : EnumPermType.PatientDOBView,true);

		public static PatientFieldShown Birthdate(long patNum,DateTime birthdate,PatientImports.FieldViewPlace fieldViewPlace) {
			return new PatientFieldShown(patNum,isSsn:false,Patients.DOBFormatHelper(birthdate,false),Patients.DOBFormatHelper(birthdate,true),Patients.IsBirthdateHidden(),fieldViewPlace);
		}

		public static PatientFieldShown Ssn(long patNum,string? ssn,PatientImports.FieldViewPlace fieldViewPlace) {
			return new PatientFieldShown(patNum,isSsn:true,ssn??"",Patients.SSNFormatHelper(ssn??"",true),Patients.IsSsnHidden(),fieldViewPlace);
		}

		///<summary>Writes the line in the Audit Trail, then shows the value. Throws ApiException when the line cannot be written: the value stays masked.</summary>
		public void View() {
			if(!CanView) {
				return;
			}
			if(IsSsn) {
				Patients.LogSsnView(_patNum,_fieldViewPlace);
			}
			else {
				Patients.LogBirthdateView(_patNum,_fieldViewPlace);
			}
			IsHidden=false;
		}
	}
}
