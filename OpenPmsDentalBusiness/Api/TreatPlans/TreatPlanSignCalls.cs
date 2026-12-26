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
using OpenPmsDental.UI;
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
		///<summary>The largest PDF that goes with the signature. A larger one is given to the API first, by itself.</summary>
		public const int PDF_BYTES_MAX=11*1024*1024;

		///<summary>Saves what was done in the two boxes of Sign TP, each by the signed-in user or by who signed in with Change User. clinicNum: the clinic the user
		///works in, whose sheet the window shows. treatPlanOld, listProcTPs: the plan and its rows as the window read them, which the signature
		///is made over: when they changed since, the API refuses. funcMakePdf: the practice's own PDF of the plan as it is signed; it gives null when it cannot be made,
		///and the API then files its own drawing. No funcMakePdf: no copy is filed. Not looked at again when the same save is sent again after a lost answer. Throws ApiException: nothing is stored then, unless the answer was lost, and the window stays open
		///with the signature.</summary>
		public static TreatPlanSignAnswer Sign(TreatPlan treatPlanOld,List<ProcTP> listProcTPs,TreatPlanSignBox signBoxPatient,TreatPlanSignBox signBoxPractice,
			long clinicNum,Func<byte[]?>? funcMakePdf)
		{
			TreatPlan treatPlanNamed=treatPlanOld.Copy();
			if(signBoxPatient.IsNameChanged) {
				treatPlanNamed.SignatureText=signBoxPatient.TypedName;
			}
			if(signBoxPractice.IsNameChanged) {
				treatPlanNamed.SignaturePracticeText=signBoxPractice.TypedName;
			}
			string keyText=GetKeyText(treatPlanNamed,listProcTPs);
			string keyTextOld=GetKeyText(treatPlanOld,listProcTPs);
			ApiTreatPlanSignBox? signBoxPatientSent=ToSent(signBoxPatient,treatPlanOld.Signature,keyTextOld,keyText);
			ApiTreatPlanSignBox? signBoxPracticeSent=ToSent(signBoxPractice,treatPlanOld.SignaturePractice,keyTextOld,keyText);
			if(signBoxPatientSent==null && signBoxPracticeSent==null) {
				signBoxPatientSent=new ApiTreatPlanSignBox();//nothing was signed: only a missing copy is filed again
			}
			TreatPlanSignature treatPlanSignature=new TreatPlanSignature { Patient=signBoxPatientSent,Practice=signBoxPracticeSent,
				ExpectedKeyText=ToBase64(keyTextOld),ClinicNum=clinicNum };
			ApiOperation apiOperation=ApiOperations.SignTreatPlan;
			JsonObject jsonObjectAnswer=TreatPlanCalls.Save<JsonObject>(treatPlanOld,apiOperation,ProcedureCalls.ToBody(treatPlanSignature),treatPlanOld.TreatPlanNum,
				funcReadETag:() => ReadETag(treatPlanOld),
				actionComplete:body => {
					if(funcMakePdf==null) {
						body["NoCopy"]=true;
						return;
					}
					byte[]? arrayPdf=funcMakePdf();
					if(arrayPdf==null || arrayPdf.Length==0) {
						return;
					}
					if(arrayPdf.Length<=PDF_BYTES_MAX) {
						body["Pdf"]=Convert.ToBase64String(arrayPdf);
						return;
					}
					body["PdfFileKey"]=SendPdf(treatPlanOld.PatNum,arrayPdf);
				},
				apiSigner:GetSigner(signBoxPatient),apiSigner2:GetSigner(signBoxPractice)).Value!;
			TreatPlan treatPlanStored=TreatPlanCalls.ToPlan(jsonObjectAnswer,apiOperation);
			if(signBoxPatient.IsBoxChanged) {
				ProcedureSaves.RefreshMultiVisits();//the chosen plan can have become the active one
			}
			return new TreatPlanSignAnswer(treatPlanStored,new[] { "ArchiveProblem","ChoiceProblem" }.Select(x => GetText(jsonObjectAnswer[x])).Where(x => x!="").ToList());
		}

		///<summary>Gives the API the copy, which waits there apart from the patient's images until the signature takes it; without one it is removed after a day. Returns its key. A refusal stops the signature:
		///nothing is stored then, and Save can be pressed again.</summary>
		private static string SendPdf(long patNum,byte[] arrayPdf) {
			Guid fileKey=Guid.NewGuid();
			ImagesArea.ImagesCalls.SendFile<DocumentFileStored>(TreatPlanCalls.GetSession(),ImagesArea.ImagesCalls.MakeFileCall(ApiOperations.UploadDocumentFile,"Document",
				new JsonObject { ["PatNum"]=patNum,["Extension"]=".pdf",["Purpose"]="TreatPlanCopy" },arrayPdf,fileKey,null));
			return fileKey.ToString("D");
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

		private static bool IsTouched(TreatPlanSignBox signBox) {
			return signBox.IsBoxChanged || signBox.IsNameChanged;
		}

		///<summary>Who did what is sent of the box, null for the signed-in user. After a Change User to the signed-in user it is their own session: the log line then says
		///"after a change of user", as the program's.</summary>
		private static ApiSigner? GetSigner(TreatPlanSignBox signBox) {
			if(!IsTouched(signBox)) {
				return null;
			}
			return signBox.Signer??(signBox.IsSignerChanged ? new ApiSigner(TreatPlanCalls.GetSession()) : null);
		}

		///<summary>What was done in one box, as the API takes it; null when there is nothing. A stored signature of a signature pad that this computer can read is
		///made again under the key a changed typed name gives (either one: the key holds both), which the API cannot do itself; it keeps its date.</summary>
		private static ApiTreatPlanSignBox? ToSent(TreatPlanSignBox signBox,string signatureStored,string keyTextOld,string keyText) {
			bool isPadAgain=!signBox.IsBoxChanged && keyText!=keyTextOld && SignatureBoxWrapper.IsTopazShaped(signatureStored) && signBox.FuncIsReadable();
			if(!IsTouched(signBox) && !isPadAgain) {
				return null;
			}
			ApiTreatPlanSignBox apiTreatPlanSignBox=new ApiTreatPlanSignBox { SignatureText=signBox.IsNameChanged ? signBox.TypedName : null,
				SignerByDomain=IsTouched(signBox) && signBox.IsSignerChanged && signBox.IsSignerByDomain ? true : (bool?)null };
			if(isPadAgain) {
				string signatureAgain=signBox.FuncGetSignature(keyText);
				if(signatureAgain!="") {
					apiTreatPlanSignBox.Topaz=new ApiTreatPlanSignBoxTopaz { Signature=signatureAgain,KeyText=ToBase64(keyText),StoredAgain=true };
				}
				return apiTreatPlanSignBox;
			}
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
				apiTreatPlanSignBox.Digital=true;//the E button's text: the API writes it again, with the same time, which the PDF shows
				apiTreatPlanSignBox.DigitalAt=PracticeClock.ToApi(signBox.FuncGetDateTimeDigital());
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
