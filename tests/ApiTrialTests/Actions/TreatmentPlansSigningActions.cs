// The treatment plans area, signing (docs/specs/api-treatment-plans.md, 3.6 and 5.4): the patient at the desk, the practice, typed names, a signature cleared, the options that were not chosen,
// and the PDF that is filed. The signatures are drawn with the same points on both sides, so what is stored can be compared.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using UnitTestsCore;
using static ApiTrialTests.Actions.TreatmentPlansActions;
using static ApiTrialTests.WindowParts;

namespace ApiTrialTests.Actions {
	///<summary>An electronic signature (the E button) has the second it was made in, inside the encryption; the comparison opens both sides' and takes that for the time of the write.</summary>
	public static class TreatmentPlansSigningActions {
		private const EnumPermType SIGN=EnumPermType.TreatPlanSign;
		private const EnumPermType EDIT=EnumPermType.TreatPlanEdit;
		private const int DAYS_OLD=30;
		private const string BOX_PATIENT="signatureBoxWrapper";
		private const string BOX_PRACTICE="signatureBoxWrapperPractice";
		private const string DRAWN="10,10;20,20;30,15";

		public static readonly TrialAction[] Actions=new[] {
			#region Signed at the desk
			new TrialAction("The patient signs the one saved plan",x => ArrangeSaved(x,0),x => SignTp(x,form => Draw(form,BOX_PATIENT))) { Permission=SIGN },
			new TrialAction("The patient signs one of two saved plans",ArrangeOptions,x => SignTp(x,form => Draw(form,BOX_PATIENT))) { Permission=SIGN },
			new TrialAction("The patient signs a plan saved a month ago",x => ArrangeSaved(x,DAYS_OLD),x => SignTp(x,form => Draw(form,BOX_PATIENT))) {
				Permission=SIGN,DaysAgo=DAYS_OLD,ChangeBack=x => DataCore.NonQ("UPDATE treatplan SET Signature='',DateTSigned='0001-01-01' WHERE TreatPlanNum="+POut.Long(x.Keys["treatplan"])) },
			new TrialAction("The practice signs a saved plan with a typed name",x => {
				ArrangeSaved(x,0);
				ArrangeSheet();
			},x => SignTp(x,form => {
				Draw(form,BOX_PRACTICE);
				Type(form,"textTypeSigPractice","Dr. Example");
			})) { Permission=SIGN },
			new TrialAction("The patient and the practice sign together, both with typed names",x => {
				ArrangeSaved(x,0);
				ArrangeSheet();
			},x => SignTp(x,form => {
				Draw(form,BOX_PATIENT);
				Type(form,"textTypeSig","Robin Example");
				Draw(form,BOX_PRACTICE);
				Type(form,"textTypeSigPractice","Dr. Example");
			})) { Permission=SIGN },
			new TrialAction("The practice signs with a typed name what the patient signed before",x => {
				ArrangeSaved(x,0);
				ArrangeSheet();
				Sign(x,DRAWN);
			},x => SignTp(x,form => {
				Draw(form,BOX_PRACTICE);
				Type(form,"textTypeSigPractice","Dr. Example");//in the key of both signatures: the patient's is stored again
			})) { Permission=SIGN },
			new TrialAction("The practice signs with a typed name what was signed electronically yesterday",x => {
				ArrangeSaved(x,1);
				ArrangeSheet();
				SignElectronically(x);
			},x => SignTp(x,form => {
				Draw(form,BOX_PRACTICE);
				Type(form,"textTypeSigPractice","Dr. Example");
			})) { Permission=SIGN,DaysAgo=1 },
			new TrialAction("The practice signs with the E button",x => {
				ArrangeSaved(x,0);
				ArrangeSheet();
			},x => SignTp(x,form => PressE(form,BOX_PRACTICE))) { Permission=SIGN },
			new TrialAction("The practice signs with the E button and a typed name what the patient signed before",x => {
				ArrangeSaved(x,0);
				ArrangeSheet();
				Sign(x,DRAWN);
			},x => SignTp(x,form => {
				PressE(form,BOX_PRACTICE);
				Type(form,"textTypeSigPractice","Dr. Example");
			})) { Permission=SIGN },
			new TrialAction("The signature is cleared in Sign TP",x => {
				ArrangeSaved(x,0);
				Sign(x,DRAWN);
			},x => SignTp(x,form => Get<SignatureBoxWrapper>(form,BOX_PATIENT).ClearSignature())) { Permission=SIGN },
			new TrialAction("Sign TP is saved and nobody signed",x => ArrangeSaved(x,0),x => SignTp(x,form => { })) { Permission=SIGN },
			new TrialAction("A saved plan is saved without a change",x => ArrangeSaved(x,0),x => InSavedPlan(x,form => Press(form,"butSave_Click"))) { Permission=EDIT },
			new TrialAction("The active plan cannot be signed",ArrangeActive,x => SignTp(x,form => { })) { Permission=EnumPermType.TPModule },
			#endregion Signed at the desk

			#region A signed plan
			new TrialAction("The signature is cleared in Edit Treatment Plan and the heading changed",x => {
				ArrangeSaved(x,DAYS_OLD);
				Sign(x,DRAWN);
				x.Kept["treatplan"]=GetPlan(x);
			},x => InSavedPlan(x,form => {
				Press(form,"butSigClear_Click");
				Type(form,"textHeading","Option A");
				Press(form,"butSave_Click");
			})) { Permission=EDIT,DaysAgo=DAYS_OLD,ChangeBack=x => {
				TreatPlan treatPlan=(TreatPlan)x.Kept["treatplan"];
				TreatPlans.Update(treatPlan,GetPlan(x));
			} },
			new TrialAction("The heading of a signed plan cannot be changed",x => {
				ArrangeSaved(x,0);
				Sign(x,DRAWN);
			},x => InSavedPlan(x,form => Type(form,"textHeading","Option A"))) { Permission=EDIT,ChangesNothing="a signed plan is locked" },
			new TrialAction("A signed plan cannot be deleted",x => {
				ArrangeSaved(x,0);
				Sign(x,DRAWN);
			},x => InSavedPlan(x,form => Press(form,"butDelete_Click"))) { Permission=EDIT,ChangesNothing="the signature has to be cleared first" },
			new TrialAction("A row of a signed plan cannot be deleted",x => {
				ArrangeSaved(x,0);
				Sign(x,DRAWN);
			},x => InRow(x,form => Press(form,"butDelete_Click"))) { Permission=EDIT,ChangesNothing="the rows of a signed plan are locked" },
			new TrialAction("The note of a plan is changed that the patient signed meanwhile on a tablet",x => ArrangeSaved(x,0),x => {
				using Form form=(Form)x.Kept["window"];
				Type(form,"textNote","Written at this desk.");
				Press(form,"butSave_Click");
				x.Say("Closed with",form.DialogResult);
			}) { Permission=EDIT,ChangesNothing="both keep the signature and say so",Read=x => Keep(x,new FormTreatPlanEdit(GetPlan(x))),Between=x => Sign(x,DRAWN) },
			#endregion A signed plan

			#region The PDF
			new TrialAction("The patient signs and a copy goes to the images",x => {
				ArrangeSaved(x,0);
				PrefT.UpdateBool(PrefName.TreatPlanSaveSignedToPdf,true);
			},x => SignTp(x,form => Draw(form,BOX_PATIENT))) { Permission=SIGN },
			new TrialAction("The patient signs a plan of ninety procedures, whose copy has several pages",x => {
				ArrangeSaved(x,0);
				ProcTP procTP=ProcTPs.RefreshForTP(x.Keys["treatplan"])[0];
				for(int i=1;i<=90;i++) {
					ProcTP procTPMore=procTP.Copy();
					procTPMore.ItemOrder=procTP.ItemOrder+100+i;
					procTPMore.Descript="Procedure "+i;
					OpenPmsDentalBusiness.Crud.ProcTPCrud.Insert(procTPMore);
				}
				PrefT.UpdateBool(PrefName.TreatPlanSaveSignedToPdf,true);
			},x => SignTp(x,form => Draw(form,BOX_PATIENT))) { Permission=SIGN },
			new TrialAction("The practice signs after the patient and a new copy goes to the images",x => {
				ArrangeSaved(x,0);
				ArrangeSheet();
				Sign(x,DRAWN);
				PrefT.UpdateBool(PrefName.TreatPlanSaveSignedToPdf,true);
			},x => SignTp(x,form => Draw(form,BOX_PRACTICE))) { Permission=SIGN },
			new TrialAction("The patient signs a plan whose copy is over 11 MB",x => {
				ArrangeSaved(x,0);
				ArrangeSheet(SheetFieldDef.NewImage(ArrangePicture(),60,940,100,91));
				PrefT.UpdateBool(PrefName.TreatPlanSaveSignedToPdf,true);
			},x => SignTp(x,form => Draw(form,BOX_PATIENT))) { Permission=SIGN },
			new TrialAction("The copy of a signed plan is gone and a new one is made",ArrangeCopyGone,x => SignTp(x,form => { })) { Permission=SIGN },
			new TrialAction("The copy of a signed plan is gone and no new one is wanted",ArrangeCopyGone,x => {
				x.Answers["Cannot find saved copy of signed PDF"]=DialogResult.No;
				SignTp(x,form => { });
			}) { Permission=SIGN },
			new TrialAction("The patient signs and the copy cannot be made",x => {
				ArrangeSaved(x,0);
				PrefT.UpdateBool(PrefName.TreatPlanSaveSignedToPdf,true);
			},x => SignTp(x,form => {
				Draw(form,BOX_PATIENT);
				FormTPsign formTPsign=(FormTPsign)form;
				formTPsign.SaveFileAsDocDelegate_=(isSigSave,sheet) => throw new IOException("The disk is full.");
				formTPsign.FuncMakePdf=sheet => throw new IOException("The disk is full.");
			})) { Permission=SIGN },
			#endregion The PDF
		};

		#region Rows
		///<summary>Two options, the crown and the filling, each saved from a plan of its own. The key "treatplan" is the option saved from the inactive one.</summary>
		private static void ArrangeOptions(TrialContext trialContext) {
			ArrangeInactive(trialContext);
			trialContext.Keys["source"]=trialContext.Keys["treatplan"];
			foreach((string key,string heading,string procedure) in new[] { ("other","Option A","procedurelog"),("treatplan","Option B","second") }) {
				TreatPlan treatPlan=TreatPlanT.CreateTreatPlan(trialContext.Keys["patient"],heading,new List<Procedure> { Procedures.GetOneProc(trialContext.Keys[procedure],false) },TreatPlanStatus.Saved,
					note:"");
				TreatPlan treatPlanOld=treatPlan.Copy();
				treatPlan.DateTP=DateTime.Today;
				TreatPlans.Update(treatPlan,treatPlanOld);
				trialContext.Keys[key]=treatPlan.TreatPlanNum;
			}
		}

		///<summary>The practice's own sheet: the built-in one with a box for the practice and both typed names.</summary>
		private static void ArrangeSheet(params SheetFieldDef[] arraySheetFieldDefs) {
			SheetDef sheetDef=SheetsInternal.GetSheetDef(SheetInternalType.TreatmentPlan);
			sheetDef.Description="Treatment plan of the trial";
			sheetDef.IsNew=true;
			SheetFieldDef sheetFieldDefPractice=SheetFieldDef.NewSigBox(243,806,364,81,SheetFieldType.SigBoxPractice);
			sheetFieldDefPractice.CanElectronicallySign=true;//without it the box has no E button
			sheetDef.SheetFieldDefs.Add(sheetFieldDefPractice);
			sheetDef.SheetFieldDefs.Add(SheetFieldDef.NewOutput("SignatureText",9,"Microsoft Sans Serif",false,243,890,170,16));
			sheetDef.SheetFieldDefs.Add(SheetFieldDef.NewOutput("SignaturePracticeText",9,"Microsoft Sans Serif",false,430,890,170,16));
			sheetDef.SheetFieldDefs.AddRange(arraySheetFieldDefs);
			SheetDefs.InsertOrUpdate(sheetDef);
			DataCore.NonQ("UPDATE sheetdef SET DateTCreated='2026-01-02 09:00:00' WHERE SheetDefNum="+POut.Long(sheetDef.SheetDefNum));//the same on both sides, which do not start in the same second
			SheetDefs.RefreshCache();
			SheetFieldDefs.RefreshCache();
			PrefT.UpdateLong(PrefName.SheetsDefaultTreatmentPlan,sheetDef.SheetDefNum);
		}

		///<summary>A picture for the sheet that no compression makes smaller: 13 MB of the same dots on both sides. Returns its name.</summary>
		private static string ArrangePicture() {
			string fileName="trial-letterhead.png";
			string path=Path.Combine(SheetUtil.GetImagePath(),fileName);
			if(File.Exists(path)) {
				return fileName;
			}
			using Bitmap bitmap=new Bitmap(2200,2000,PixelFormat.Format24bppRgb);
			BitmapData bitmapData=bitmap.LockBits(new Rectangle(0,0,bitmap.Width,bitmap.Height),ImageLockMode.WriteOnly,bitmap.PixelFormat);
			try {
				byte[] arrayBytes=new byte[bitmapData.Stride*bitmapData.Height];
				new Random(7).NextBytes(arrayBytes);
				Marshal.Copy(arrayBytes,0,bitmapData.Scan0,arrayBytes.Length);
			}
			finally {
				bitmap.UnlockBits(bitmapData);
			}
			bitmap.Save(path,ImageFormat.Png);
			return fileName;
		}

		private static void ArrangeCopyGone(TrialContext trialContext) {
			ArrangeSaved(trialContext,0);
			Sign(trialContext,DRAWN);
			DataCore.NonQ("UPDATE treatplan SET DocNum=6999999 WHERE TreatPlanNum="+POut.Long(trialContext.Keys["treatplan"]));
			PrefT.UpdateBool(PrefName.TreatPlanSaveSignedToPdf,true);
		}

		///<summary>The patient's signature is there already.</summary>
		private static void Sign(TrialContext trialContext,string points) {
			StoreSignature(trialContext,arrayKey => OpenPmsDentalBusiness.UI.SigBox.EncryptSigString(arrayKey,points));
		}

		///<summary>As the E button made it at nine o'clock on the day of the plan.</summary>
		private static void SignElectronically(TrialContext trialContext) {
			StoreSignature(trialContext,arrayKey => {
				using SignatureBox signatureBox=new SignatureBox();
				signatureBox.SetKeyString(System.Text.Encoding.UTF8.GetString(arrayKey));
				signatureBox.SetDigitalSig("Digitally Signed by "+Security.CurUser.UserName+" (UserNum:"+Security.CurUser.UserNum+")\r\nDate Signed: "+GetPlan(trialContext).DateTP.AddHours(9).ToString());
				return signatureBox.GetSigString();
			});
		}

		private static void StoreSignature(TrialContext trialContext,Func<byte[],string> funcEncrypt) {
			TreatPlan treatPlanOld=GetPlan(trialContext);
			TreatPlan treatPlan=treatPlanOld.Copy();
			treatPlan.Signature=funcEncrypt(System.Text.Encoding.UTF8.GetBytes(TreatPlans.GetKeyDataForSignatureSaving(treatPlan,ProcTPs.RefreshForTP(treatPlan.TreatPlanNum))));
			treatPlan.DateTSigned=treatPlan.DateTP.AddHours(9);
			TreatPlans.Update(treatPlan,treatPlanOld);
		}
		#endregion Rows

		#region Clicks
		private static void PressE(Form form,string box) {
			SignatureBoxWrapper signatureBoxWrapper=Get<SignatureBoxWrapper>(form,box);
			if(!signatureBoxWrapper.Enabled || !signatureBoxWrapper.Visible || !Get<Control>(signatureBoxWrapper,"butESign").Visible) {
				throw new ControlIsOffException("the E button of "+box+" is off in "+form.GetType().Name);
			}
			Press(signatureBoxWrapper,"butESign_Click");
		}

		///<summary>Sign TP of the module on the plan of the key "treatplan", then Save, and what the window would show of the signatures afterwards.</summary>
		private static void SignTp(TrialContext trialContext,Action<Form> action) {
			trialContext.Windows[nameof(FormTPsign)]=form => {
				action(form);
				try {
					Press(form,"butSave_Click");
				}
				catch(IOException ex) {
					trialContext.Say("Save broke",ex.Message);
				}
			};
			InModule(trialContext,"treatplan",controlTreat => Press(controlTreat,"ToolBarMainSign_Click"));
			TreatPlan treatPlan=GetPlan(trialContext);
			List<ProcTP> listProcTPs=ProcTPs.RefreshForTP(treatPlan.TreatPlanNum);
			SaySignature(trialContext,"The patient's signature",treatPlan,listProcTPs,treatPlan.Signature);
			SaySignature(trialContext,"The practice's signature",treatPlan,listProcTPs,treatPlan.SignaturePractice);
		}

		private static void SaySignature(TrialContext trialContext,string what,TreatPlan treatPlan,List<ProcTP> listProcTPs,string signature) {
			if(string.IsNullOrEmpty(signature)) {
				trialContext.Say(what,"none");
				return;
			}
			using SignatureBoxWrapper signatureBoxWrapper=new SignatureBoxWrapper { SignatureMode=SignatureBoxWrapper.SigMode.TreatPlan };
			TreatPlanSigning.FillSignature(signatureBoxWrapper,treatPlan.SigIsTopaz,treatPlan,listProcTPs,signature);
			trialContext.Say(what,signatureBoxWrapper.IsValid && !signatureBoxWrapper.SigIsBlank ? "valid" : "invalid");
		}

		///<summary>Signs with the mouse: one line, and the pen up (0,0).</summary>
		private static void Draw(Form form,string box) {
			SignatureBoxWrapper signatureBoxWrapper=Get<SignatureBoxWrapper>(form,box);
			if(!signatureBoxWrapper.Enabled) {
				throw new ControlIsOffException(box+" is off in "+form.GetType().Name);
			}
			signatureBoxWrapper.ClearSignature();
			Get<SignatureBox>(signatureBoxWrapper,"signatureBox").SetPointList(new List<PointF> { new PointF(6,6),new PointF(18,14),new PointF(40,9),new PointF(0,0) });
		}
		#endregion Clicks
	}
}
