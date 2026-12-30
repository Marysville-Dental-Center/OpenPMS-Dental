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
		///<summary>The value is not on this computer: View brings it.</summary>
		private bool _isLeftOut;

		///<summary>For Edit Referral, whose source has a number of its own; 0 for every other place.</summary>
		private readonly long _referralNum;

		private PatientFieldShown(long patNum,bool isSsn,string textFull,string textMasked,bool isHidden,PatientImports.FieldViewPlace fieldViewPlace,long referralNum=0) {
			_patNum=patNum;
			_referralNum=referralNum;
			_fieldViewPlace=fieldViewPlace;
			_textMasked=textMasked;
			IsSsn=isSsn;
			TextFull=textFull;
			IsHidden=(isHidden && textMasked!=textFull) || (isSsn && PatientCalls.IsSsnMask(textFull));//nothing to hide when there is no value; a mask of the OpenPMS API is one already
		}

		public bool IsSsn { get; }
		///<summary>READS-EDITPAT: read through the OpenPMS API it is a mask until View.</summary>
		public string TextFull { get; private set; }
		public bool IsHidden { get; private set; }
		public string Text => IsHidden ? _textMasked : TextFull;
		///<summary>View is there: the value is masked, and the user has the right to see it (the preference masks it for everybody). Without a patient there is none, as each look is
		///written to the patient's Audit Trail.</summary>
		public bool CanView => IsHidden && _patNum>0 && Security.IsAuthorized(IsSsn ? EnumPermType.PatientSSNView : EnumPermType.PatientDOBView,true);

		public static PatientFieldShown Birthdate(long patNum,DateTime birthdate,PatientImports.FieldViewPlace fieldViewPlace) {
			return new PatientFieldShown(patNum,isSsn:false,Patients.DOBFormatHelper(birthdate,false),Patients.DOBFormatHelper(birthdate,true),Patients.IsBirthdateHidden(),fieldViewPlace);
		}

		///<summary>Of the patient's row, also one that came without the birth date.</summary>
		public static PatientFieldShown Birthdate(Patient patient,PatientImports.FieldViewPlace fieldViewPlace) {
			return patient.IsBirthdateTold ? Birthdate(patient.PatNum,patient.Birthdate,fieldViewPlace) : BirthdateLeftOut(patient.PatNum,fieldViewPlace);
		}

		///<summary>READS-APPT: a birth date that the OpenPMS API left out for this user. It is drawn as a masked one, and View asks for it.</summary>
		public static PatientFieldShown BirthdateLeftOut(long patNum,PatientImports.FieldViewPlace fieldViewPlace) {
			return new PatientFieldShown(patNum,isSsn:false,"",Patients.GetBirthdateMask(),isHidden:true,fieldViewPlace) { _isLeftOut=true };
		}

		///<summary>A number that the OpenPMS API masked for this user (xxxxx1234) is one that is not here: View asks for it, whichever area read it.</summary>
		public static PatientFieldShown Ssn(long patNum,string? ssn,PatientImports.FieldViewPlace fieldViewPlace,long referralNum=0) {
			return new PatientFieldShown(patNum,isSsn:true,ssn??"",Patients.SSNFormatHelper(ssn??"",true),Patients.IsSsnHidden(),fieldViewPlace,referralNum) { _isLeftOut=PatientCalls.IsSsnMask(ssn) };
		}

		///<summary>Writes the line in the Audit Trail, then shows the value. Throws ApiException when the line cannot be written: the value stays masked.</summary>
		public void View() {
			if(!CanView) {
				return;
			}
			if(_isLeftOut) {
				Api.PatientFieldShown patientFieldShown=PatientImports.ShowField(_patNum,IsSsn,_fieldViewPlace,_referralNum);//with its line in the Audit Trail
				TextFull=IsSsn ? patientFieldShown.SSN??"" : Patients.DOBFormatHelper(patientFieldShown.Birthdate?.ToDateTime(TimeOnly.MinValue)??DateTime.MinValue,false);
				_isLeftOut=false;
			}
			else if(IsSsn) {
				TextFull=Patients.ViewSsn(_patNum,TextFull,_fieldViewPlace,_referralNum);
			}
			else {
				Patients.LogBirthdateView(_patNum,_fieldViewPlace);
			}
			IsHidden=false;
		}
	}
}
