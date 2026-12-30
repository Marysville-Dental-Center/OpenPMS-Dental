// The rules of Sign TP (docs/specs/api-treatment-plans.md, section 3.6; docs/port-notes/BUGS-PROCS.md): which signature, typed name and date a
// save changes. Out of the window, so they are testable without one. A plan has two signatures under one key, which holds both typed names: a
// change of one name changes the key of both, so the other signature is stored again under the new key, or the save is refused when this computer
// cannot read it.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using OpenPmsDental.UI;

namespace OpenPmsDentalBusiness {
	///<summary>One signature box of Sign TP with its typed name, as the user left it.</summary>
	public class TreatPlanSignBox {
		///<summary>The user signed in the box or cleared it.</summary>
		public bool IsBoxChanged;
		///<summary>The user changed the typed name. Always false when the sheet has no field for one.</summary>
		public bool IsNameChanged;
		///<summary>Only used when IsNameChanged.</summary>
		public string TypedName {
			get => _typedName;
			set => _typedName=SignedTexts.Value(value);//the signature is made over it
		}
		private string _typedName="";
		///<summary>True when the box shows the stored signature, so it can be stored again under another key.</summary>
		public Func<bool> FuncIsReadable=() => false;
		///<summary>The box's signature under the hashed key; "" for an empty box.</summary>
		public Func<string,string> FuncGetSignature=x => "";
		public Func<bool> FuncGetIsTopaz=() => false;
		///<summary>What was drawn in the program's own box, a list of points for each stroke, and the box's size: for the OpenPMS API, which encrypts it itself. Null for
		///an electronic signature, which is no drawing.</summary>
		public Func<(List<List<PointF>>? listStrokes,SizeF sizeBox)> FuncGetStrokes=() => (new List<List<PointF>>(),SizeF.Empty);
		///<summary>When the electronic signature was made (the E button), by the practice's clock.</summary>
		public Func<DateTime> FuncGetDateTimeDigital=() => DateTime.MinValue;
		///<summary>Change User was used for the box. Signer: who signs since then, for the OpenPMS API; null for the signed-in user.</summary>
		public bool IsSignerChanged;
		public Api.ApiSigner? Signer;
		///<summary>They signed in with a domain account.</summary>
		public bool IsSignerByDomain;
	}

	public static class TreatPlanSigning {
		///<summary>True when the patient or the practice signed the plan: then it is locked until the signature is cleared (RULES-B, B5,
		///docs/specs/inventory-answers.md).</summary>
		public static bool IsSigned(TreatPlan treatPlan) {
			return IsSignedByPatient(treatPlan) || treatPlan.HasSignaturePracticeUnread || !string.IsNullOrEmpty(treatPlan.SignaturePractice);
		}

		public static bool IsSignedByPatient(TreatPlan treatPlan) {
			return treatPlan.HasSignatureUnread || !string.IsNullOrEmpty(treatPlan.Signature);
		}

		///<summary>Shows a stored signature of the plan in the box, valid or not. The signature is bound to each row's amount as text. Signatures made by the OpenPMS API
		///(the website, a tablet) are bound to it with a decimal point, so a computer that writes a decimal comma tries that too.</summary>
		public static void FillSignature(SignatureBoxWrapper signatureBoxWrapper,bool isTopaz,TreatPlan treatPlan,List<ProcTP> listProcTPs,string signature) {
			string keyData=TreatPlans.GetKeyDataForSignatureHash(treatPlan,listProcTPs);
			signatureBoxWrapper.FillSignature(isTopaz,keyData,signature);
			string keyDataInvariant=TreatPlans.GetKeyDataForSignatureHash(treatPlan,listProcTPs,CultureInfo.InvariantCulture);
			if(keyDataInvariant!=keyData && !signatureBoxWrapper.IsValid) {
				signatureBoxWrapper.FillSignature(isTopaz,keyDataInvariant,signature);
			}
		}

		///<summary>Why Delete of Edit Treatment Plan stops before anything is deleted, or "". treatPlanOld is the plan as the window read it, treatPlanWindow
		///as the user left it: a signature cleared in the window is still stored until the plan is saved (RULES-B, B7).</summary>
		public static string GetDeleteProblem(TreatPlan treatPlanOld,TreatPlan treatPlanWindow) {
			string message=TreatPlans.GetSaveProblem(treatPlanOld);
			return message!="" ? message : GetDeleteProblemOfWindow(treatPlanOld,treatPlanWindow);
		}

		///<summary>The same without a look at the plan as it is stored now, where the OpenPMS API refuses.</summary>
		public static string GetDeleteProblemOfWindow(TreatPlan treatPlanOld,TreatPlan treatPlanWindow) {
			if(!IsSigned(treatPlanOld)) {
				return "";
			}
			if(IsSigned(treatPlanWindow)) {
				return Lans.g("TreatPlans","Clear the signature first.");
			}
			return Lans.g("TreatPlans","The signature is cleared when you save. Save first, then delete the plan.");
		}

		///<summary>True when the module's note box may not change the note of this plan: a saved plan that is signed, or that the user may not edit
		///(TreatPlanEdit with its date limit). The note of an active or inactive plan needs no permission.</summary>
		public static bool IsNoteLocked(TreatPlan treatPlan) {
			return treatPlan.TPStatus==TreatPlanStatus.Saved
				&& (IsSigned(treatPlan) || !Security.IsAuthorized(EnumPermType.TreatPlanEdit,treatPlan.DateTP,true));
		}

		///<summary>Why this save is refused, or "": a typed name changed, and a signature the user did not make again is from a signature pad this
		///computer cannot read, so it could not follow the name and would become invalid.</summary>
		public static string GetProblem(TreatPlan treatPlan,TreatPlanSignBox signBoxPatient,TreatPlanSignBox signBoxPractice) {
			if(!signBoxPatient.IsNameChanged && !signBoxPractice.IsNameChanged) {
				return "";
			}
			if(!IsUnreadablePad(treatPlan.Signature,signBoxPatient) && !IsUnreadablePad(treatPlan.SignaturePractice,signBoxPractice)) {
				return "";
			}
			return Lans.g("FormTPsign","This plan has a signature from a signature pad that this computer cannot read, and a changed typed name would make it "
				+"invalid. Put the typed name back as it was, or clear that signature and sign again.");
		}

		private static bool IsUnreadablePad(string signature,TreatPlanSignBox signBox) {
			return !signBox.IsBoxChanged && SignatureBoxWrapper.IsTopazShaped(signature) && !signBox.FuncIsReadable();
		}

		///<summary>A copy of the plan as stored with what the user did in the two boxes. treatPlan itself is not changed, so a failure (a
		///Helper32Exception of a signature pad) leaves nothing half done. A box the user did not touch keeps its name, signature and date.</summary>
		public static TreatPlan GetSigned(TreatPlan treatPlan,List<ProcTP> listProcTPs,TreatPlanSignBox signBoxPatient,TreatPlanSignBox signBoxPractice,
			Func<DateTime> funcNow)
		{
			TreatPlan treatPlanSigned=treatPlan.Copy();
			if(signBoxPatient.IsNameChanged) {
				treatPlanSigned.SignatureText=signBoxPatient.TypedName;
			}
			if(signBoxPractice.IsNameChanged) {
				treatPlanSigned.SignaturePracticeText=signBoxPractice.TypedName;
			}
			bool isKeyChanged=TreatPlans.GetKeyDataForSignatureHash(treatPlan,listProcTPs)!=TreatPlans.GetKeyDataForSignatureHash(treatPlanSigned,listProcTPs);
			string keyData=TreatPlans.GetKeyDataForSignatureSaving(treatPlanSigned,listProcTPs);
			treatPlanSigned.Signature=GetSignature(treatPlan.Signature,signBoxPatient,isKeyChanged,keyData);
			treatPlanSigned.SignaturePractice=GetSignature(treatPlan.SignaturePractice,signBoxPractice,isKeyChanged,keyData);
			treatPlanSigned.DateTSigned=GetDateSigned(treatPlan.DateTSigned,treatPlan.Signature,treatPlanSigned.Signature,treatPlanSigned.SignatureText,
				signBoxPatient,funcNow);
			treatPlanSigned.DateTPracticeSigned=GetDateSigned(treatPlan.DateTPracticeSigned,treatPlan.SignaturePractice,treatPlanSigned.SignaturePractice,
				treatPlanSigned.SignaturePracticeText,signBoxPractice,funcNow);
			//One column for two boxes: the last one signed.
			if(string.IsNullOrEmpty(treatPlanSigned.Signature) && string.IsNullOrEmpty(treatPlanSigned.SignaturePractice)) {
				treatPlanSigned.SigIsTopaz=false;
			}
			else if(signBoxPractice.IsBoxChanged && !string.IsNullOrEmpty(treatPlanSigned.SignaturePractice)) {
				treatPlanSigned.SigIsTopaz=signBoxPractice.FuncGetIsTopaz();
			}
			else if(signBoxPatient.IsBoxChanged && !string.IsNullOrEmpty(treatPlanSigned.Signature)) {
				treatPlanSigned.SigIsTopaz=signBoxPatient.FuncGetIsTopaz();
			}
			return treatPlanSigned;
		}

		private static string GetSignature(string signatureStored,TreatPlanSignBox signBox,bool isKeyChanged,string keyData) {
			if(signBox.IsBoxChanged) {
				return signBox.FuncGetSignature(keyData);
			}
			if(!isKeyChanged || string.IsNullOrEmpty(signatureStored) || !signBox.FuncIsReadable()) {
				return signatureStored;//unchanged; one that was already invalid stays as it is
			}
			return signBox.FuncGetSignature(keyData);
		}

		private static DateTime GetDateSigned(DateTime dateTStored,string signatureStored,string signature,string typedName,TreatPlanSignBox signBox,
			Func<DateTime> funcNow)
		{
			if(!signBox.IsBoxChanged && !signBox.IsNameChanged) {
				return dateTStored;
			}
			if(!string.IsNullOrEmpty(signature) || (signBox.IsNameChanged && !string.IsNullOrEmpty(typedName))) {
				return funcNow();
			}
			if(!string.IsNullOrEmpty(signatureStored) || string.IsNullOrEmpty(typedName)) {
				return DateTime.MinValue;//cleared
			}
			return dateTStored;//a plan signed with a typed name alone
		}

		///<summary>Why the signatures cannot be stored, or "": the plan was deleted or signed since it was read (treatPlanOld), or its note, date or
		///rows changed, which the signature covers.</summary>
		public static string GetChangedMessage(TreatPlan treatPlanOld,List<ProcTP> listProcTPsOld) {
			string message=TreatPlans.GetSaveProblem(treatPlanOld);
			if(message!="") {
				return message;
			}
			TreatPlan treatPlanDb=TreatPlans.GetOne(treatPlanOld.TreatPlanNum);
			if(treatPlanDb!=null && TreatPlans.GetKeyDataForSignatureHash(treatPlanDb,ProcTPs.RefreshForTP(treatPlanOld.TreatPlanNum))
				==TreatPlans.GetKeyDataForSignatureHash(treatPlanOld,listProcTPsOld))
			{
				return "";
			}
			return Lans.g("FormTPsign","This treatment plan was changed by someone else while it was open here, so it was not signed. Close this window, look at "
				+"the plan again and then sign it.");
		}
	}
}
