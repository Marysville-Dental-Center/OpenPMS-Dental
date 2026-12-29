// MA-ROUTE-TP (docs/specs/api-treatment-plans.md, 5.4 and 7): Sign TP's Save through the OpenPMS API: both boxes, the typed names and the PDF of the practice's own
// sheet in one request. The signature the patient gave is never asked for again: a refusal leaves the window open with it, and what fails after it is stored is
// only shown.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.TreatPlansArea;

namespace OpenPmsDental {
	public partial class FormTPsign {
		///<summary>Makes the PDF of the plan as it is signed, from the sheet: ControlTreat.MakeTreatPlanPdf. The API files it.</summary>
		public Func<Sheet?,byte[]>? FuncMakePdf { get; set; }

		///<summary>Who signed in with Change User: 1 the patient's box, 2 the practice's. Signed out when the window closes.</summary>
		private readonly ApiSigners _apiSigners;

		///<summary>Saves and closes the window, or shows why nothing was saved.</summary>
		private void SaveRouted(TreatPlanSignBox treatPlanSignBoxPatient,TreatPlanSignBox treatPlanSignBoxPractice) {
			bool isChanged=treatPlanSignBoxPatient.IsBoxChanged || treatPlanSignBoxPatient.IsNameChanged || treatPlanSignBoxPractice.IsBoxChanged
				|| treatPlanSignBoxPractice.IsNameChanged;
			TreatPlanSignAnswer treatPlanSignAnswer;
			try {
				SaveSignature();//into TreatPlanCur and the sheet, for the PDF
				bool isPdfWanted=IsPdfWanted(treatPlanSignBoxPatient,treatPlanSignBoxPractice);
				if(!isChanged && !isPdfWanted) {
					SecurityLogs.MakeLogEntry(EnumPermType.TreatPlanEdit,TreatPlanCur.PatNum,"Sign TP");//as before; the API is sent nothing, so it writes none
					DialogResult=DialogResult.OK;
					return;
				}
				TreatPlanCur.ListProcTPs=_listProcTPs;
				if(DoPrintUsingSheets) {
					SheetParameter.SetParameter(SheetTP,"TreatPlan",TreatPlanCur);
				}
				treatPlanSignAnswer=TreatPlanSignCalls.Sign(_treatPlanOld,_listProcTPs,treatPlanSignBoxPatient,treatPlanSignBoxPractice,Clinics.ClinicNum,
					isPdfWanted ? MakePdf : (Func<byte[]?>?)null);
			}
			catch(Helper32Exception ex) {
				MessageBox.Show(this,ex.Message);
				return;
			}
			catch(ApiException ex) {
				MessageBox.Show(this,TreatPlanCalls.GetUserText(ex));
				return;
			}
			TreatPlanCur.Signature=treatPlanSignAnswer.TreatPlan.Signature;
			TreatPlanCur.SignatureText=treatPlanSignAnswer.TreatPlan.SignatureText;
			TreatPlanCur.DateTSigned=treatPlanSignAnswer.TreatPlan.DateTSigned;
			TreatPlanCur.SignaturePractice=treatPlanSignAnswer.TreatPlan.SignaturePractice;
			TreatPlanCur.SignaturePracticeText=treatPlanSignAnswer.TreatPlan.SignaturePracticeText;
			TreatPlanCur.DateTPracticeSigned=treatPlanSignAnswer.TreatPlan.DateTPracticeSigned;
			TreatPlanCur.SigIsTopaz=treatPlanSignAnswer.TreatPlan.SigIsTopaz;
			TreatPlanCur.DocNum=treatPlanSignAnswer.TreatPlan.DocNum;
			if(treatPlanSignAnswer.Problems.Count>0) {
				MessageBox.Show(this,string.Join("\r\n\r\n",treatPlanSignAnswer.Problems));
			}
			DialogResult=DialogResult.OK;
		}

		///<summary>Whether the practice's PDF is to be filed, by the rule and with the question of the direct save (butSave_Click): a box was signed or given another name, or
		///the plan has no copy, and the box has a signature; or the user wants a copy whose file is gone to be made again. Not wanted, none is filed. The direct save asks after the signature is stored; here the signature
		///and the copy are one request, so it asks before.</summary>
		private bool IsPdfWanted(TreatPlanSignBox treatPlanSignBoxPatient,TreatPlanSignBox treatPlanSignBoxPractice) {
			if(!PrefC.GetBool(PrefName.TreatPlanSaveSignedToPdf)) {
				return false;
			}
			bool hasPatient=!string.IsNullOrEmpty(TreatPlanCur.Signature);
			bool hasPractice=!string.IsNullOrEmpty(TreatPlanCur.SignaturePractice);
			bool isPatient=treatPlanSignBoxPatient.IsBoxChanged || treatPlanSignBoxPatient.IsNameChanged || TreatPlanCur.DocNum==0;
			bool isPractice=treatPlanSignBoxPractice.IsBoxChanged || treatPlanSignBoxPractice.IsNameChanged || TreatPlanCur.DocNum==0;
			if(TreatPlanCur.DocNum>0 && !(IsCopyThere??Documents.DocExists(TreatPlanCur.DocNum))) {
				isPatient=MsgBox.Show(this,MsgBoxButtons.YesNo,"Cannot find saved copy of signed PDF, would you like to resave the document?");
				isPractice=isPatient;
			}
			return FuncMakePdf!=null && ((isPatient && hasPatient) || (isPractice && hasPractice));
		}

		///<summary>Null when it cannot be made: the plan is signed all the same, and the API files a copy of its own.</summary>
		private byte[]? MakePdf() {
			try {
				return FuncMakePdf!(SheetTP);
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException || ex is InvalidOperationException || ex is ArgumentException
				|| ex is System.Runtime.InteropServices.ExternalException)
			{
				ApiLog.Write("MA-ROUTE-TP: the PDF of treatment plan "+TreatPlanCur.TreatPlanNum+" could not be made ("+ex.GetType().Name+"); it is signed without it.");
				return null;
			}
		}
	}
}
