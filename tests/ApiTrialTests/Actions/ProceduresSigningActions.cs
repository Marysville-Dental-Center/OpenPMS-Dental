// The procedures area, signatures on notes (docs/specs/api-procedures.md, 7.1; port note MA-ROUTE-PROC): in the Group Note window with the pen and with the E button, by the signed-in user and by a
// colleague who comes in with Change User, over a changed text, on a signed and on a locked note, and Sign Note of the Chart for several notes at once.
// What a pen drew goes to the API as strokes; the E button's text is encrypted on this computer with the key text the API gives.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using UnitTestsCore;
using static ApiTrialTests.WindowParts;

namespace ApiTrialTests.Actions {
	public static class ProceduresSigningActions {
		private const string BOX="signatureBoxWrapper";
		private const string BOX_SECOND="signatureBoxWrapper2";
		private const string COLLEAGUE=TrialUser.Administrator;
		private const EnumPermType NOTE=EnumPermType.ProcCompleteNote;

		public static readonly TrialAction[] Actions=new[] {
			#region The group note
			new TrialAction("A group note is signed with the pen",ArrangeGroupNote,x => InGroupNote(x,form => {
				Draw(form,BOX);
				Press(form,"butSave_Click");
			})) { Permission=NOTE },
			new TrialAction("A group note is signed with the E button",ArrangeGroupNote,x => InGroupNote(x,form => {
				PressE(form,BOX);
				Press(form,"butSave_Click");
			})) { Permission=NOTE },
			new TrialAction("A group note is changed and signed with the pen",ArrangeGroupNote,x => InGroupNote(x,form => {
				Type(form,"textNotes","Both went well.\r\nNext visit in a week.");
				Draw(form,BOX);
				Press(form,"butSave_Click");
			})) { Permission=NOTE },
			new TrialAction("A group note is changed and signed with the E button",ArrangeGroupNote,x => InGroupNote(x,form => {
				Type(form,"textNotes","Both went well.\r\nNext visit in a week.");
				PressE(form,BOX);
				Press(form,"butSave_Click");
			})) { Permission=NOTE },
			new TrialAction("A group note is signed with the E button and locked",x => {
				ArrangeGroupNote(x);
				PrefT.UpdateBool(PrefName.ProcLockingIsAllowed,true);
			},x => InGroupNote(x,form => {
				PressE(form,BOX);
				Press(form,"butLock_Click");
			})) { Permission=NOTE },
			new TrialAction("A new group note is signed with the E button",ArrangeTwo,x => {
				List<Procedure> listProcedures=GetProcedures(x);
				Procedure procedureGroup=GroupNoteL.Insert(x.Keys["patient"],listProcedures,out List<ProcGroupItem> listProcGroupItems);
				x.Windows[nameof(FormProcGroup)]=form => {
					Type(form,"textNotes","Both went well.");
					PressE(form,BOX);
					Press(form,"butSave_Click");
				};
				using FormProcGroup formProcGroup=new FormProcGroup { ProcedureGroup=procedureGroup,ListProcGroupItems=listProcGroupItems,ListProcedures=listProcedures };
				x.Say("Closed with",formProcGroup.ShowDialog());
				if(formProcGroup.DialogResult==DialogResult.OK) {
					GroupNoteL.Kept(procedureGroup,listProcedures);
					SaySignatures(x,procedureGroup.ProcNum);
				}
			}) { Permission=EnumPermType.ProcComplCreate },
			new TrialAction("The signature of a group note is cleared",x => ArrangeSigned(x,TrialUser.FrontDesk),x => InGroupNote(x,form => {
				Get<SignatureBoxWrapper>(form,BOX).ClearSignature();
				Press(form,"butSave_Click");
			})) { Permission=NOTE },
			new TrialAction("The signer changes a signed group note and signs it again",x => ArrangeSigned(x,TrialUser.FrontDesk),x => InGroupNote(x,form => {
				Type(form,"textNotes","Both went well. The bite was checked.");
				PressE(form,BOX);
				Press(form,"butSave_Click");
			})) { Permission=NOTE },
			new TrialAction("The signer changes a signed group note and leaves it unsigned",x => ArrangeSigned(x,TrialUser.FrontDesk),x => InGroupNote(x,form => {
				Type(form,"textNotes","Both went well. The bite was checked.");
				Press(form,"butSave_Click");
			})) { Permission=NOTE },
			#endregion The group note

			#region Another person
			new TrialAction("A colleague signs a group note with the pen after Change User",ArrangeGroupNote,x => InGroupNote(x,form => {
				ChangeUser(x,form,"butChangeUser_Click");
				Draw(form,BOX);
				Press(form,"butSave_Click");
			})) { Permission=NOTE },
			new TrialAction("A colleague signs again a group note that somebody signed, who hears of it",x => {
				ArrangeSigned(x,TrialUser.FrontDesk);
				TellAboutSignatures(TrialUser.FrontDesk);
			},x => InGroupNote(x,form => {
				ChangeUser(x,form,"butChangeUser_Click");
				PressE(form,BOX);
				Press(form,"butSave_Click");
			})) { Permission=NOTE },
			new TrialAction("A colleague whose password the domain checked signs a group note",x => ArrangeSigned(x,TrialUser.FrontDesk),x => InGroupNote(x,form => {
				ChangeUser(x,form,"butChangeUser_Click",isDomainAuthenticated:true);
				PressE(form,BOX);
				Press(form,"butSave_Click");
			})) { Permission=NOTE },
			new TrialAction("A colleague is the second to sign a group note",x => {
				ArrangeSigned(x,TrialUser.FrontDesk);
				ShowSecondSignature();
			},x => InGroupNote(x,form => {
				ChangeUser(x,form,"butChangeUser2_Click");
				PressE(form,BOX_SECOND);
				Press(form,"butSave_Click");
			})) { Permission=NOTE },
			new TrialAction("Two people sign a group note together, the second one with the pen and by the domain",x => {
				ArrangeGroupNote(x);
				ShowSecondSignature();
			},x => InGroupNote(x,form => {
				PressE(form,BOX);
				ChangeUser(x,form,"butChangeUser2_Click",isDomainAuthenticated:true);
				Draw(form,BOX_SECOND);
				Press(form,"butSave_Click");
			})) { Permission=NOTE },
			new TrialAction("The second to sign a group note uses the pen, beside a colleague's signature",x => {
				ArrangeSigned(x,TrialUser.Administrator);
				ShowSecondSignature();
			},x => InGroupNote(x,form => {
				Draw(form,BOX_SECOND);
				Press(form,"butSave_Click");
			})) { Permission=NOTE },
			new TrialAction("The second to sign a group note signs again with the E button",x => {
				ArrangeSigned(x,TrialUser.Administrator);
				SignSecond(x,TrialUser.FrontDesk);
				ShowSecondSignature();
			},x => InGroupNote(x,form => {
				PressE(form,BOX_SECOND);
				Press(form,"butSave_Click");
			})) { Permission=NOTE },
			new TrialAction("Both signatures of a group note are made again, the first one by a colleague",x => {
				ArrangeSigned(x,TrialUser.Administrator);
				SignSecond(x,TrialUser.FrontDesk);
				ShowSecondSignature();
			},x => InGroupNote(x,form => {
				ChangeUser(x,form,"butChangeUser_Click");
				PressE(form,BOX);
				PressE(form,BOX_SECOND);
				Press(form,"butSave_Click");
				if(form.DialogResult!=DialogResult.OK) {//through the API, once more
					PressE(form,BOX_SECOND);
					Press(form,"butSave_Click");
				}
			})) { Permission=NOTE },
			#endregion Another person

			#region Sign Note in the Chart
			new TrialAction("Two notes are signed at once with the E button, a third has no text",ArrangeNotes,x => SignNotes(x,form => PressE(form,BOX))) { Permission=NOTE },
			new TrialAction("Two notes are signed at once with the pen",ArrangeNotes,x => SignNotes(x,form => Draw(form,BOX))) { Permission=NOTE },
			new TrialAction("A colleague signs two notes at once",ArrangeNotes,x => SignNotes(x,form => {
				ChangeUser(x,form,"butChangeUser_Click");
				PressE(form,BOX);
			})) { Permission=NOTE },
			new TrialAction("A note that is signed is not signed again",x => {
				ArrangeNotes(x);
				Sign(x,"procedurelog",TrialUser.FrontDesk);
			},x => SignNotes(x,form => PressE(form,BOX))) { Permission=NOTE },
			#endregion Sign Note in the Chart

			#region A locked note
			new TrialAction("A line signed with the pen is added to a locked note",ArrangeLocked,x => Append(x,form => Draw(form,BOX))),
			new TrialAction("A line signed with the E button is added to a locked note",ArrangeLocked,x => Append(x,form => PressE(form,BOX))),
			new TrialAction("A line signed with the E button is added to a locked note that a colleague signed, who hears of it",x => {
				ArrangeNotes(x);
				Sign(x,"procedurelog",COLLEAGUE);
				Lock(x,"procedurelog");
				TellAboutSignatures(COLLEAGUE);
			},x => Append(x,form => PressE(form,BOX))),
			new TrialAction("A line is added unsigned to a locked note that a colleague signed",x => {
				ArrangeNotes(x);
				Sign(x,"procedurelog",COLLEAGUE);
				Lock(x,"procedurelog");
			},x => Append(x,form => { })),
			new TrialAction("A line signed with the E button is added to a locked group note",x => {
				ArrangeSigned(x,TrialUser.FrontDesk);
				Lock(x,"group");
			},x => {
				x.Windows[nameof(FormProcNoteAppend)]=form => {
					Type(form,"textAppended","The patient called: no pain.");
					PressE(form,BOX);
					Press(form,"butSave_Click");
				};
				InGroupNote(x,form => Press(form,"butAppend_Click"));
			}),
			#endregion A locked note
		};

		#region Rows
		private static Procedure GetProcedure(TrialContext trialContext,string key) {
			return Procedures.GetOneProc(trialContext.Keys[key],true);
		}

		private static List<Procedure> GetProcedures(TrialContext trialContext) {
			return new List<Procedure> { GetProcedure(trialContext,"procedurelog"),GetProcedure(trialContext,"second") };
		}

		private static void ArrangeTwo(TrialContext trialContext) {
			Patient patient=Rows.NewPatient();
			trialContext.Keys["patient"]=patient.PatNum;
			trialContext.Keys["procedurelog"]=ProcedureT.CreateProcedure(patient,"D2740",ProcStat.C,"3",1200).ProcNum;
			trialContext.Keys["second"]=ProcedureT.CreateProcedure(patient,"D2392",ProcStat.C,"14",200).ProcNum;
		}

		private static void ArrangeGroupNote(TrialContext trialContext) {
			ArrangeTwo(trialContext);
			trialContext.Keys["group"]=GroupNoteL.Insert(trialContext.Keys["patient"],GetProcedures(trialContext),out _).ProcNum;
			WriteNote(trialContext,"group","Both went well.");
		}

		private static void ArrangeSigned(TrialContext trialContext,string userName) {
			ArrangeGroupNote(trialContext);
			Sign(trialContext,"group",userName);
		}

		///<summary>Two procedures with a note of their own, as before the group notes, and one without.</summary>
		private static void ArrangeNotes(TrialContext trialContext) {
			ArrangeTwo(trialContext);
			trialContext.Keys["third"]=ProcedureT.CreateProcedure(Patients.GetPat(trialContext.Keys["patient"]),"D1110",ProcStat.C,"",90).ProcNum;
			WriteNote(trialContext,"procedurelog","Shade A2.\r\nSensitive to cold.");
			WriteNote(trialContext,"second","Two surfaces.");
		}

		private static void ArrangeLocked(TrialContext trialContext) {
			ArrangeNotes(trialContext);
			Lock(trialContext,"procedurelog");
		}

		private static void WriteNote(TrialContext trialContext,string key,string note) {
			Procedure procedureOld=GetProcedure(trialContext,key);
			Procedure procedure=procedureOld.Copy();
			procedure.Note=note;
			procedure.UserNum=Security.CurUser.UserNum;
			Procedures.Update(procedure,procedureOld);
		}

		private static void Lock(TrialContext trialContext,string key) {
			DataCore.NonQ("UPDATE procedurelog SET IsLocked=1 WHERE ProcNum="+POut.Long(trialContext.Keys[key]));
		}

		///<summary>Somebody signed the note with the pen before.</summary>
		private static void Sign(TrialContext trialContext,string key,string userName) {
			Procedure procedureOld=GetProcedure(trialContext,key);
			Procedure procedure=procedureOld.Copy();
			procedure.UserNum=GetUser(userName).UserNum;
			using SignatureBox signatureBox=new SignatureBox();
			signatureBox.SetAutoKeyData(key=="group" ? GroupNotes.GetSignatureKey(procedure,ProcGroupItems.GetForGroup(procedure.ProcNum)) : Procedures.GetSignatureKeyData(procedure));
			signatureBox.SetPointList(new List<PointF> { new PointF(5,5),new PointF(25,17),new PointF(0,0) });
			procedure.Signature=signatureBox.GetSigString();
			Procedures.Update(procedure,procedureOld);
		}

		///<summary>Somebody was the second to sign the group note, with the pen, before.</summary>
		private static void SignSecond(TrialContext trialContext,string userName) {
			Procedure procedureOld=GetProcedure(trialContext,"group");
			ProcNotes.CopySecondSignatureTo(ProcNotes.GetNewestForProc(procedureOld.ProcNum),procedureOld);
			Procedure procedure=procedureOld.Copy();
			procedure.UserNum2=GetUser(userName).UserNum;
			using SignatureBox signatureBox=new SignatureBox();
			signatureBox.SetAutoKeyData(GroupNoteSignatures.GetSignatureKey2(procedure,ProcGroupItems.GetForGroup(procedure.ProcNum)));
			signatureBox.SetPointList(new List<PointF> { new PointF(7,5),new PointF(20,12),new PointF(0,0) });
			procedure.Signature2=signatureBox.GetSigString();
			Procedures.Update(procedure,procedureOld);
		}

		///<summary>The user wants to hear when somebody takes their signature away.</summary>
		private static void TellAboutSignatures(string userName) {
			AlertCategory alertCategory=new AlertCategory { InternalName="",Description="Signatures of the trial",IsHQCategory=false };
			alertCategory.AlertCategoryNum=AlertCategories.Insert(alertCategory);
			AlertCategoryLinks.Insert(new AlertCategoryLink { AlertCategoryNum=alertCategory.AlertCategoryNum,AlertType=AlertType.SignatureCleared });
			AlertSubs.Insert(new AlertSub { UserNum=GetUser(userName).UserNum,ClinicNum=-1,AlertCategoryNum=alertCategory.AlertCategoryNum });
			AlertCategories.GetTableFromCache(true);
			AlertCategoryLinks.GetTableFromCache(true);
		}

		///<summary>A setting of the practice, which only the administrator may save.</summary>
		private static void ShowSecondSignature() {
			Userod userod=Security.CurUser;
			Security.CurUser=GetUser(TrialUser.Administrator);
			try {
				ChartNoteSettings.Save(true);
			}
			finally {
				Security.CurUser=userod;
			}
		}

		private static Userod GetUser(string userName) {
			return Userods.GetUserByNameNoCache(userName);
		}
		#endregion Rows

		#region Clicks
		///<summary>Opens the group note, and says afterwards what the window would show of its signatures: the program's own check of what is stored, whoever wrote it.</summary>
		private static void InGroupNote(TrialContext trialContext,Action<Form> action) {
			trialContext.Windows[nameof(FormProcGroup)]=action;
			using(FormProcGroup formProcGroup=new FormProcGroup { ProcedureGroup=GetProcedure(trialContext,"group"),ListProcGroupItems=ProcGroupItems.GetForGroup(trialContext.Keys["group"]),
				ListProcedures=GetProcedures(trialContext) }) {
				trialContext.Say("Closed with",formProcGroup.ShowDialog());
			}
			SaySignatures(trialContext,trialContext.Keys["group"]);
		}

		private static void SignNotes(TrialContext trialContext,Action<Form> action) {
			trialContext.Windows[nameof(FormSignNotes)]=form => {
				action(form);
				Press(form,"butSign_Click");
			};
			using(FormSignNotes formSignNotes=new FormSignNotes(new[] { "procedurelog","second","third" }.Select(x => trialContext.Keys[x]).ToList(),x => false)) {
				trialContext.Say("Closed with",formSignNotes.ShowDialog());
				trialContext.Say("Notes signed",formSignNotes.CountSigned);
			}
			SaySignatures(trialContext,trialContext.Keys["procedurelog"]);
			SaySignatures(trialContext,trialContext.Keys["second"]);
			SaySignatures(trialContext,trialContext.Keys["third"]);
		}

		private static void Append(TrialContext trialContext,Action<Form> action) {
			trialContext.Windows[nameof(FormProcNoteAppend)]=form => {
				Type(form,"textAppended","The patient called: no pain.");
				action(form);
				Press(form,"butSave_Click");
			};
			using(FormProcNoteAppend formProcNoteAppend=new FormProcNoteAppend { ProcedureCur=GetProcedure(trialContext,"procedurelog") }) {
				trialContext.Say("Closed with",formProcNoteAppend.ShowDialog());
			}
			SaySignatures(trialContext,trialContext.Keys["procedurelog"]);
		}

		///<summary>The sign-in window of Change User lets the colleague in: which password it was is not what is tried here. With isDomainAuthenticated it says that the domain checked it.</summary>
		private static void ChangeUser(TrialContext trialContext,Form form,string button,bool isDomainAuthenticated=false) {
			trialContext.Windows[nameof(FormLogOn)]=formLogOn => {
				Set(formLogOn,"UserodSimpleSwitch",GetUser(COLLEAGUE));
				Set(formLogOn,"IsDomainAuthenticated",isDomainAuthenticated);
				formLogOn.DialogResult=DialogResult.OK;
			};
			Press(form,button);
		}

		private static SignatureBoxWrapper GetBox(Form form,string box) {
			SignatureBoxWrapper signatureBoxWrapper=Get<SignatureBoxWrapper>(form,box);
			if(!signatureBoxWrapper.Enabled || !signatureBoxWrapper.Visible) {
				throw new ControlIsOffException(box+" is off in "+form.GetType().Name);
			}
			return signatureBoxWrapper;
		}

		///<summary>One line with the mouse, and the pen up (0,0).</summary>
		private static void Draw(Form form,string box) {
			SignatureBoxWrapper signatureBoxWrapper=GetBox(form,box);
			signatureBoxWrapper.ClearSignature();//the box says that it changed
			Get<SignatureBox>(signatureBoxWrapper,"signatureBox").SetPointList(new List<PointF> { new PointF(6,6),new PointF(18,14),new PointF(40,9),new PointF(0,0) });
		}

		private static void PressE(Form form,string box) {
			Press(GetBox(form,box),"butESign_Click");
		}

		private static void SaySignatures(TrialContext trialContext,long procNum) {
			ProcNote? procNote=ProcNotes.GetNewestForProc(procNum);
			if(procNote==null) {
				trialContext.Say("The note","none");
				return;
			}
			Procedure procedure=Procedures.GetOneProc(procNum,true);
			ProcNotes.CopySecondSignatureTo(procNote,procedure);
			bool isGroup=ProcedureCodes.GetStringProcCode(procedure.CodeNum)==ProcedureCodes.GroupProcCode;
			List<ProcGroupItem> listProcGroupItems=ProcGroupItems.GetForGroup(procNum);
			string Check(bool isTopaz,string keyText,string signature,long userNum) {
				if(string.IsNullOrEmpty(signature)) {
					return "none";
				}
				using SignatureBoxWrapper signatureBoxWrapper=new SignatureBoxWrapper();
				signatureBoxWrapper.FillSignature(isTopaz,keyText,signature);
				return (signatureBoxWrapper.IsValid && !signatureBoxWrapper.SigIsBlank ? "valid" : "invalid")+", of "+Userods.GetName(userNum);
			}
			trialContext.Say("Signature",Check(procedure.SigIsTopaz,isGroup ? GroupNotes.GetSignatureKey(procedure,listProcGroupItems) : Procedures.GetSignatureKeyData(procedure),
				procedure.Signature,procedure.UserNum));
			if(isGroup) {
				trialContext.Say("Second signature",Check(procedure.SigIsTopaz2,GroupNoteSignatures.GetSignatureKey2(procedure,listProcGroupItems),procedure.Signature2,procedure.UserNum2));
			}
		}
		#endregion Clicks
	}
}
