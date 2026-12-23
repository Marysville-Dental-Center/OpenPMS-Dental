// MA-ROUTE-TP (docs/specs/api-treatment-plans.md, 3.6 and 5.4): Sign TP through the OpenPMS API: both boxes, both typed names and the practice's PDF in one
// request (signTreatPlan). The API encrypts what was drawn under the key the program uses, so the signature is valid in every window that shows it, declines the
// options the patient did not choose, makes the chosen plan's source active, and files the PDF. A signature that is stored stays, whatever fails after it.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Procs;

namespace OpenPmsDentalBusiness.Api.TreatPlansArea {
	///<summary>What became of a plan that was signed. The plan is stored in every case.</summary>
	public sealed class TreatPlanSignAnswer {
		///<summary>As it is stored.</summary>
		public TreatPlan TreatPlan { get; }
		///<summary>What could not be done beside storing the signature, in the API's words for staff, one text each: no copy was filed, the patient's choice is not
		///complete. To be shown; the signature is never asked for again because of one.</summary>
		public IReadOnlyList<string> Problems { get; }

		public TreatPlanSignAnswer(TreatPlan treatPlan,IReadOnlyList<string> listProblems) {
			TreatPlan=treatPlan;
			Problems=listProblems;
		}
	}

	public static class TreatPlanSignCalls {
		///<summary>The largest PDF the API takes. A larger one is not sent, and the API then files its own copy.</summary>
		public const int PDF_BYTES_MAX=11*1024*1024;

		///<summary>Saves what the user did in the two boxes of Sign TP. treatPlanOld, listProcTPs: the plan and its rows as the window read them, which the signature
		///is made over: when they changed since, the API refuses. funcMakePdf: the practice's own PDF of the plan as it is signed, null for none; not called again
		///when the same save is sent again after a lost answer. Throws ApiException: nothing is stored then, unless the answer was lost, and the window stays open
		///with the signature.</summary>
		public static TreatPlanSignAnswer Sign(TreatPlan treatPlanOld,List<ProcTP> listProcTPs,TreatPlanSignBox signBoxPatient,TreatPlanSignBox signBoxPractice,
			Func<byte[]?> funcMakePdf)
		{
			TreatPlan treatPlanNamed=treatPlanOld.Copy();
			if(signBoxPatient.IsNameChanged) {
				treatPlanNamed.SignatureText=signBoxPatient.TypedName;
			}
			if(signBoxPractice.IsNameChanged) {
				treatPlanNamed.SignaturePracticeText=signBoxPractice.TypedName;
			}
			string keyText=GetKeyText(treatPlanNamed,listProcTPs);
			ApiTreatPlanSignBox? signBoxPatientSent=ToSent(signBoxPatient,keyText);
			ApiTreatPlanSignBox? signBoxPracticeSent=ToSent(signBoxPractice,keyText);
			if(signBoxPatientSent==null && signBoxPracticeSent==null) {
				signBoxPatientSent=new ApiTreatPlanSignBox();//nothing was signed: only a missing copy is filed again
			}
			TreatPlanSignature treatPlanSignature=new TreatPlanSignature { Patient=signBoxPatientSent,Practice=signBoxPracticeSent,
				ExpectedKeyText=ToBase64(GetKeyText(treatPlanOld,listProcTPs)) };
			ApiOperation apiOperation=ApiOperations.SignTreatPlan;
			JsonObject jsonObjectAnswer=TreatPlanCalls.Save<JsonObject>(treatPlanOld,apiOperation,ProcedureCalls.ToBody(treatPlanSignature),treatPlanOld.TreatPlanNum,
				funcReadETag:() => ReadETag(treatPlanOld),
				actionComplete:body => {
					byte[]? arrayPdf=funcMakePdf();
					if(arrayPdf!=null && arrayPdf.Length>0 && arrayPdf.Length<=PDF_BYTES_MAX) {
						body["Pdf"]=Convert.ToBase64String(arrayPdf);
					}
				}).Value!;
			TreatPlan treatPlanStored=TreatPlanCalls.ToPlan(jsonObjectAnswer,apiOperation);
			if(signBoxPatient.IsBoxChanged) {
				ProcedureSaves.RefreshMultiVisits();//the chosen plan can have become the active one
			}
			return new TreatPlanSignAnswer(treatPlanStored,new[] { "ArchiveProblem","ChoiceProblem" }.Select(x => GetText(jsonObjectAnswer[x])).Where(x => x!="").ToList());
		}

		private static string GetText(JsonNode? jsonNode) {
			return jsonNode is JsonValue jsonValue && jsonValue.TryGetValue(out string? text) ? text??"" : "";
		}

		private static string ReadETag(TreatPlan treatPlanOld) {
			TreatPlan treatPlanStored;
			string eTag;
			try {
				(treatPlanStored,eTag)=TreatPlanCalls.Read(treatPlanOld.TreatPlanNum);
			}
			catch(ApiException ex) when(ex.Status==404) {
				throw TreatPlanCalls.MakeRefused(ApiOperations.SignTreatPlan,"not_found",TreatPlans.GetTextDeleted());
			}
			if(!TreatPlanSaves.IsSameSignatures(treatPlanStored,treatPlanOld)) {
				throw TreatPlanCalls.MakeRefused(ApiOperations.SignTreatPlan,"signature_changed",TreatPlans.GetTextSignaturesChanged());
			}
			return eTag;
		}

		///<summary>The 16 characters a signature of the plan is encrypted with, as the API makes them: amounts with a decimal point on every computer.</summary>
		private static string GetKeyText(TreatPlan treatPlan,List<ProcTP> listProcTPs) {
			return TreatPlans.GetHashStringForSignature(TreatPlans.GetKeyDataForSignatureHash(treatPlan,listProcTPs,CultureInfo.InvariantCulture));
		}

		private static string ToBase64(string keyText) {
			return Convert.ToBase64String(Encoding.ASCII.GetBytes(keyText));
		}

		///<summary>What the user did in one box, as the API takes it; null when it was not touched.</summary>
		private static ApiTreatPlanSignBox? ToSent(TreatPlanSignBox signBox,string keyText) {
			if(!signBox.IsBoxChanged && !signBox.IsNameChanged) {
				return null;
			}
			ApiTreatPlanSignBox apiTreatPlanSignBox=new ApiTreatPlanSignBox { SignatureText=signBox.IsNameChanged ? signBox.TypedName : null };
			if(!signBox.IsBoxChanged) {
				return apiTreatPlanSignBox;
			}
			if(signBox.FuncGetIsTopaz()) {
				string signature=signBox.FuncGetSignature(keyText);
				if(signature=="") {
					apiTreatPlanSignBox.Clear=true;
				}
				else {
					apiTreatPlanSignBox.Topaz=new ApiTreatPlanSignBoxTopaz { Signature=signature,KeyText=ToBase64(keyText) };
				}
				return apiTreatPlanSignBox;
			}
			(List<List<PointF>>? listStrokes,SizeF sizeBox)=signBox.FuncGetStrokes();
			if(listStrokes==null) {
				apiTreatPlanSignBox.Digital=true;//the E button's text: the API writes who signed and when
			}
			else if(listStrokes.Count==0) {
				apiTreatPlanSignBox.Clear=true;
			}
			else {
				apiTreatPlanSignBox.Strokes=listStrokes.Select(x => x.Select(y => new List<decimal> { ToCoordinate(y.X),ToCoordinate(y.Y) }).ToList()).ToList();
				apiTreatPlanSignBox.BoxWidth=(decimal)sizeBox.Width;
				apiTreatPlanSignBox.BoxHeight=(decimal)sizeBox.Height;
			}
			return apiTreatPlanSignBox;
		}

		///<summary>A point just outside the box, which a pen can reach, is on its edge.</summary>
		private static decimal ToCoordinate(float value) {
			return Math.Round((decimal)Math.Clamp(value,0f,100000f),1);
		}
	}
}
