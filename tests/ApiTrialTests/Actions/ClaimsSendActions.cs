// The claims area: Insurance Claims (validate, Undo, delete), prints, and the sends that the program makes through its own connection while the OpenPMS API keeps the claims
// (docs/specs/legacy-claims-sending.md). A send is a file in the action's folder: the connection used here has no upload and no program, so nothing reaches anybody.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Eclaims;
using UnitTestsCore;
using static ApiTrialTests.Actions.ClaimsWindows;
using static ApiTrialTests.WindowParts;
using ApiArea=OpenPmsDentalBusiness.Api.ApiArea;
using ApiClaims=OpenPmsDentalBusiness.Api.ApiClaims;
using ApiRouting=OpenPmsDentalBusiness.Api.ApiRouting;

namespace ApiTrialTests.Actions {
	public static class ClaimsSendActions {
		private const string CONNECTION="Example clearinghouse";
		private const long CONNECTION_NUM=6000901;
		///<summary>Below the action's folder, which is the current one during a send: so the clearinghouse's row is the same on both sides.</summary>
		private const string FOLDER="files";
		public static readonly TrialAction[] Actions=new[] {
			#region Insurance Claims
			new TrialAction("Insurance Claims validates a claim that has all it needs",ClaimsDailyActions.ArrangeToSendByApi,ClaimsDailyActions.WithoutClearinghouse(x => InClaims(x,form => {
				SelectClaims(form,x.Keys["claim"]);
				Press(form,"toolBarButValidate_Click");
				SayMissing(x,form);
			}))) { Permission=EnumPermType.ClaimSend,ChangesNothing="a validation only reads" },
			new TrialAction("Insurance Claims validates a claim that has not",x => {
				ClaimsDailyActions.ArrangeToSendByApi(x);
				DataCore.NonQ("UPDATE inssub SET SubscriberID='' WHERE InsSubNum="+POut.Long(x.Keys["inssub"]));
				DataCore.NonQ("UPDATE patient SET Birthdate='0001-01-01',Address='' WHERE PatNum="+POut.Long(x.Keys["patient"]));
			},ClaimsDailyActions.WithoutClearinghouse(x => InClaims(x,form => {
				SelectClaims(form,x.Keys["claim"]);
				Press(form,"toolBarButValidate_Click");
				SayMissing(x,form);
			}))) { Permission=EnumPermType.ClaimSend,ChangesNothing="a validation only reads" },
			new TrialAction("Undo takes a sent claim back",x => {
				ArrangeToSend(x);
				Etranss.SetClaimSentOrPrinted(x.Keys["claim"],"W",x.Keys["patient"],x.Keys["clearinghouse"],EtransType.ClaimSent,7,0);
			},Undo) { Permission=EnumPermType.ClaimSend },
			new TrialAction("Undo takes a printed claim back",x => {
				ArrangeToSend(x);
				Etranss.SetClaimSentOrPrinted(x.Keys["claim"],"W",x.Keys["patient"],0,EtransType.ClaimPrinted,0,0);
			},Undo) { Permission=EnumPermType.ClaimSend },
			new TrialAction("Undo of a claim that was received",x => {
				ArrangeToSend(x);
				Etranss.SetClaimSentOrPrinted(x.Keys["claim"],"W",x.Keys["patient"],0,EtransType.ClaimPrinted,0,0);
				SetPaid(x.Keys["claim"],100,500);
			},Undo) { Permission=EnumPermType.ClaimSend },
			new TrialAction("Insurance Claims deletes a claim without procedures",x => {
				ArrangeToSend(x);
				DataCore.NonQ("DELETE FROM claimproc WHERE ClaimNum="+POut.Long(x.Keys["claim"]));
			},x => InClaims(x,form => {
				SelectClaims(form,x.Keys["claim"]);
				Press(form,"menuItemDeleteClaim_Click");
			})) { Permission=EnumPermType.ClaimDelete },
			new TrialAction("Insurance Claims does not delete a claim with procedures",ArrangeToSend,x => InClaims(x,form => {
				SelectClaims(form,x.Keys["claim"]);
				Press(form,"menuItemDeleteClaim_Click");
			})) { Permission=EnumPermType.ClaimDelete,ChangesNothing="the window says that the claim has procedures" },
			new TrialAction("The note of a sent claim is changed in its history",x => {
				ArrangeToSend(x);
				Etranss.SetClaimSentOrPrinted(x.Keys["claim"],"W",x.Keys["patient"],0,EtransType.ClaimPrinted,0,0);
			},x => Edit(x,form => {
				On(x,nameof(FormEtransEdit),formEtrans => Type(formEtrans,"textNote","Asked the payer on the phone"));
				Press(form,"butHistory_Click");
			},"")) { Permission=EnumPermType.ClaimSend },
			new TrialAction("The notes of a sent claim and of the answer to it are changed in its history",x => {
				ArrangeToSend(x);
				Etrans etrans=Etranss.SetClaimSentOrPrinted(x.Keys["claim"],"W",x.Keys["patient"],0,EtransType.ClaimPrinted,0,0);
				EtransMessageText etransMessageText=new EtransMessageText { MessageText="Example report: the claim was accepted." };
				EtransMessageTexts.Insert(etransMessageText);
				long etransNumAnswer=Etranss.Insert(new Etrans { DateTimeTrans=DateTime.Today.AddHours(9),PatNum=x.Keys["patient"],Etype=EtransType.TextReport,EtransMessageTextNum=etransMessageText.EtransMessageTextNum,Note="" });
				DataCore.NonQ("UPDATE etrans SET AckEtransNum="+POut.Long(etransNumAnswer)+" WHERE EtransNum="+POut.Long(etrans.EtransNum));
			},x => Edit(x,form => {
				On(x,nameof(FormEtransEdit),formEtrans => {
					Type(formEtrans,"textNote","Asked the payer on the phone");
					Type(formEtrans,"textAckNote","The payer has it");
				});
				Press(form,"butHistory_Click");
			},"")) { Permission=EnumPermType.ClaimSend },
			#endregion Insurance Claims

			#region Printed
			new TrialAction("A claim is printed",ArrangeToSend,x => Print(x,"claim")) { Permission=EnumPermType.ClaimSend },
			new TrialAction("A sent claim is printed again",x => {
				ArrangeToSend(x);
				SetSent(x.Keys["claim"],5);
			},x => Print(x,"claim")) { Permission=EnumPermType.ClaimSend },
			new TrialAction("A received claim is printed",x => {
				ArrangeToSend(x);
				SetSent(x.Keys["claim"],5);
				SetPaid(x.Keys["claim"],100,500);
			},x => Print(x,"claim")) { Permission=EnumPermType.ClaimSend },
			new TrialAction("A claim whose benefits the patient gets is printed and received without a payment",x => {
				ArrangeNotAssigned(x);
				SetToSend(x);
			},x => Print(x,"claim")) { Permission=EnumPermType.ClaimSend },
			new TrialAction("The first claim of two whose benefits the patient gets is printed",x => {
				ArrangeNotAssigned(x,isTwoPlans:true);
				SetToSend(x);
			},x => Print(x,"claim")) { Permission=EnumPermType.ClaimSend },
			#endregion Printed

			#region Sent by the program for the API
			new TrialAction("Send in Edit Claim makes the clearinghouse's file",ArrangeLegacy,x => Send(x,() => Edit(x,form => Press(form,"butSend_Click"),""))) { Permission=EnumPermType.ClaimSend },
			new TrialAction("Send in Edit Claim saves what was changed first",ArrangeLegacy,x => Send(x,() => Edit(x,form => {
				Type(form,"textNote","Sent with a note");
				Press(form,"butSend_Click");
			},""))) { Permission=EnumPermType.ClaimSend },
			new TrialAction("Send in Edit Claim of a claim that lacks something",x => {
				ArrangeLegacy(x);
				DataCore.NonQ("UPDATE inssub SET SubscriberID='' WHERE InsSubNum="+POut.Long(x.Keys["inssub"]));
			},x => Send(x,() => Edit(x,form => Press(form,"butSend_Click"),""))) { Permission=EnumPermType.ClaimSend },
			new TrialAction("Send in Edit Claim when the clearinghouse's folder is gone",x => {
				ArrangeLegacy(x);
				DataCore.NonQ("UPDATE clearinghouse SET ExportPath='gone' WHERE ClearinghouseNum="+POut.Long(x.Keys["clearinghouse"]));
				Clearinghouses.RefreshCache();
			},x => {
				x.Answers["Attempt to create?"]=DialogResult.No;
				Send(x,() => Edit(x,form => Press(form,"butSend_Click"),""));
			}) { Permission=EnumPermType.ClaimSend },
			new TrialAction("Resend as the original",x => {
				ArrangeLegacy(x);
				SetAssigned(x);
				SetSent(x.Keys["claim"],5);
			},x => Resend(x,"radioClaimOriginal_Click")) { Permission=EnumPermType.ClaimSend },
			new TrialAction("Resend as a replacement",x => {
				ArrangeLegacy(x);
				SetAssigned(x);
				DataCore.NonQ("UPDATE claim SET OrigRefNum='EXAMPLEORIGINAL' WHERE ClaimNum="+POut.Long(x.Keys["claim"]));//the payer's number of the claim that is replaced
				SetSent(x.Keys["claim"],5);
			},x => Resend(x,"radioClaimReplacement_Click")) { Permission=EnumPermType.ClaimSend },
			new TrialAction("Resend as the original, when the patient gets the benefits",x => {
				ArrangeLegacyNotAssigned(x);
				SetSent(x.Keys["claim"],5);
			},x => Resend(x,"radioClaimOriginal_Click")) { Permission=EnumPermType.ClaimSend },
			//The claim was sent longer ago than this user may change it: they may still send it (row 19 of MA-ROUTE-CLAIMS.md).
			new TrialAction("Resend as the original, by somebody who may not change it any more",x => {
				ArrangeLegacy(x);
				SetAssigned(x);
				SetSent(x.Keys["claim"],20);
			},x => Resend(x,"radioClaimOriginal_Click")) { Permission=EnumPermType.ClaimSend,User=TrialUser.LimitedInDays },
			new TrialAction("Resend as a replacement, by somebody who may not change it any more",x => {
				ArrangeLegacy(x);
				SetAssigned(x);
				DataCore.NonQ("UPDATE claim SET OrigRefNum='EXAMPLEORIGINAL' WHERE ClaimNum="+POut.Long(x.Keys["claim"]));//the payer's number of the claim that is replaced
				SetSent(x.Keys["claim"],20);
			},x => Resend(x,"radioClaimReplacement_Click")) { Permission=EnumPermType.ClaimSend,User=TrialUser.LimitedInDays },
			new TrialAction("Resend as the original, when the patient gets the benefits, by somebody who may not change it any more",x => {
				ArrangeLegacyNotAssigned(x);
				SetSent(x.Keys["claim"],20);
			},x => Resend(x,"radioClaimOriginal_Click")) { Permission=EnumPermType.ClaimSend,User=TrialUser.LimitedInDays },
			new TrialAction("A claim whose benefits the patient gets is sent twice",ArrangeLegacyNotAssigned,x => {
				Send(x,() => Edit(x,form => Press(form,"butSend_Click"),""));
				x.Say("Sends",Etranss.GetHistoryOneClaim(x.Keys["claim"]).Count);
				Send(x,() => Edit(x,form => Press(form,"butSend_Click"),""));
				x.Say("Sends after the second",Etranss.GetHistoryOneClaim(x.Keys["claim"]).Count);
			}) { Permission=EnumPermType.ClaimSend },
			new TrialAction("A claim whose send was in doubt was sent, and is marked so",x => {
				ArrangeToSend(x);
				SetAssigned(x);//one whose benefits the patient gets is received at once through the API, as after every send; the program's own way only marks it (UnconfirmedSendsAtApi)
			},x => {
				DateTime dateTimeSent=DateTime.Today.AddDays(-1).AddHours(10);
				Etrans etrans=new Etrans { ClaimNum=x.Keys["claim"],PatNum=x.Keys["patient"],DateTimeTrans=dateTimeSent };
				if(ApiRouting.IsRouted(ApiArea.Claims)) {
					x.Say("Marked",typeof(UnconfirmedSendsAtApi).GetMethod("MarkSentByApi",BindingFlags.Static|BindingFlags.NonPublic)!.Invoke(null,new object[] { etrans }));
					return;
				}
				Claims.SetClaimSentForApi(etrans.ClaimNum,dateTimeSent.Date,dateTimeSent.Date);
				x.Say("Marked",true);
			}) { Permission=EnumPermType.ClaimSend },
			new TrialAction("Insurance Claims sends a claim",ArrangeLegacy,x => SendAll(x,"claim")) { Permission=EnumPermType.ClaimSend },
			new TrialAction("Insurance Claims sends the claims of two patients in one file",x => {
				ArrangeToSend(x);
				DataCore.NonQ("UPDATE patient SET FName='Casey' WHERE PatNum="+POut.Long(x.Keys["patient"]));//the list is in the order of day and name, open for two of one name
				x.Keys["other_claim"]=x.Keys["claim"];
				ArrangeLegacy(x);
			},x => SendAll(x,"claim","other_claim")) { Permission=EnumPermType.ClaimSend },
			new TrialAction("Insurance Claims sends a claim whose benefits the patient gets",x => {
				ArrangeNotAssigned(x);
				SetToSend(x);
				SetSender(isProgram:true);
			},x => SendAll(x,"claim")) { Permission=EnumPermType.ClaimSend },
			new TrialAction("A sent claim is undone while the program sends",x => {
				ArrangeLegacy(x);
				Etranss.SetClaimSentOrPrinted(x.Keys["claim"],"W",x.Keys["patient"],x.Keys["clearinghouse"],EtransType.ClaimSent,7,0);
			},x => Send(x,() => Undo(x))) { Permission=EnumPermType.ClaimSend },
			#endregion Sent by the program for the API
		}.Select(WithChangeBack).ToArray();

		public static readonly TrialRace[] Races=new[] {
			new TrialRace("Two people print the same claim",ArrangeToSend,x => MarkPrintedAndReceived(x.Keys["claim"]),x => MarkPrintedAndReceived(x.Keys["claim"]),x => {
				ClaimsActions.SayAfter(x);
				x.Say("Prints",Etranss.GetHistoryOneClaim(x.Keys["claim"]).Count);
			}) { Permission=EnumPermType.ClaimSend },
			new TrialRace("Two people send the same claim",ArrangeLegacy,x => Send(x,() => Edit(x,form => Press(form,"butSend_Click"),"")),
				x => Send(x,() => Edit(x,form => Press(form,"butSend_Click"),"")),x => {
				ClaimsActions.SayAfter(x);
				x.Say("Sends",Etranss.GetHistoryOneClaim(x.Keys["claim"]).Count);
				SetSender(isProgram:false);//as the action before left it: what a race arranges is compared too, and the direct way arranges it twice
			}) { Permission=EnumPermType.ClaimSend },
			new TrialRace("Two people send the same claim, when the patient gets the benefits",ArrangeLegacyNotAssigned,x => Send(x,() => Edit(x,form => Press(form,"butSend_Click"),"")),
				x => Send(x,() => Edit(x,form => Press(form,"butSend_Click"),"")),x => {
				ClaimsActions.SayAfter(x);
				x.Say("Sends",Etranss.GetHistoryOneClaim(x.Keys["claim"]).Count);
				SetSender(isProgram:false);
			}) { Permission=EnumPermType.ClaimSend },
		};

		#region Rows
		///<summary>A claim that waits to be sent, with all that a file for a clearinghouse needs, and a clearinghouse of its own.</summary>
		internal static void ArrangeToSend(TrialContext trialContext) {
			ArrangeClaim(trialContext);
			SetToSend(trialContext);
		}

		///<summary>So that the program sends it: the setting is on, and the OpenPMS API keeps the claims all the same.</summary>
		private static void ArrangeLegacy(TrialContext trialContext) {
			ArrangeToSend(trialContext);
			SetProgramSends(trialContext);
		}

		private static void ArrangeLegacyNotAssigned(TrialContext trialContext) {
			ArrangeNotAssigned(trialContext);
			SetToSend(trialContext);
			SetProgramSends(trialContext);
		}

		private static void SetProgramSends(TrialContext trialContext) {
			//Without this the program makes no file. The connection still reaches nothing: no address and no sign-in, only a folder below the action's own.
			DataCore.NonQ("UPDATE clearinghouse SET IsClaimExportAllowed=1 WHERE ClearinghouseNum="+POut.Long(trialContext.Keys["clearinghouse"]));
			Clearinghouses.RefreshCache();
			SetSender(isProgram:true);
		}

		private static void SetAssigned(TrialContext trialContext) {
			DataCore.NonQ("UPDATE inssub SET AssignBen=1 WHERE InsSubNum="+POut.Long(trialContext.Keys["inssub"]));
		}

		private static void ArrangeNotAssigned(TrialContext trialContext,bool isTwoPlans=false) {
			if(isTwoPlans) {
				ArrangeWorkOfTwoPlans(trialContext);
			}
			else {
				ArrangeWork(trialContext);
			}
			SetPrefs((PrefName.InsAutoReceiveNoAssign,"1"));
			DataCore.NonQ("UPDATE inssub SET AssignBen=0 WHERE InsSubNum="+POut.Long(trialContext.Keys["inssub"]));
			NewClaims(trialContext);
		}

		private static void SetToSend(TrialContext trialContext) {
			Claim claim=Claims.GetClaim(trialContext.Keys["claim"]);
			DataCore.NonQ("UPDATE provider SET FName='Example',NationalProvID='1234567893',SSN='123456789',UsingTIN=1,StateLicense='EX1234' WHERE ProvNum IN ("+POut.Long(claim.ProvBill)+","+POut.Long(claim.ProvTreat)+")");
			DataCore.NonQ("UPDATE clinic SET Address='1 Example Plaza',City='Salem',State='OR',Zip='973010001',Phone='5035550190',BillingAddress='',PayToAddress='' WHERE ClinicNum="+POut.Long(Rows.CLINIC));
			DataCore.NonQ("UPDATE inssub SET ReleaseInfo=1 WHERE InsSubNum="+POut.Long(claim.InsSubNum));
			Providers.RefreshCache();
			Clinics.RefreshCache();
			if(!trialContext.Keys.ContainsKey("clearinghouse")) {
				DataCore.NonQ("DELETE FROM clearinghouse WHERE Description='"+CONNECTION+"'");//of the action before
				Clearinghouse clearinghouse=new Clearinghouse { Description=CONNECTION,CommBridge=EclaimsCommBridge.None,Eformat=ElectronicClaimFormat.x837D_5010_dental,ExportPath=FOLDER,ResponsePath="",
					ISA05="ZZ",SenderTIN="ZZEXAMPLE",ISA07="ZZ",ISA08="EXAMPLERECEIVER",ISA15="T",SenderName="Example Billing Service",SenderTelephone="5035550199",GS03="EXAMPLERECEIVER",ClientProgram="",
					LastBatchNumber=40 };
				//The same number on both sides: a preference names it.
				DataCore.NonQ("UPDATE clearinghouse SET ClearinghouseNum="+CONNECTION_NUM+",HqClearinghouseNum="+CONNECTION_NUM+" WHERE ClearinghouseNum="+POut.Long(Clearinghouses.Insert(clearinghouse)));
				trialContext.Keys["clearinghouse"]=CONNECTION_NUM;
			}
			Clearinghouses.RefreshCache();
			SetPrefs((PrefName.ClearinghouseDefaultDent,POut.Long(trialContext.Keys["clearinghouse"])));
		}
		#endregion Rows

		#region What a click does
		///<summary>Insurance Claims, as the main menu opens it. It asks every clearinghouse for reports first, and the start has them all off.</summary>
		private static void InClaims(TrialContext trialContext,Action<Form> action) {
			using FormClaimsSend formClaimsSend=new FormClaimsSend();
			Show(trialContext,formClaimsSend,action,"");
			SayClaims(trialContext);
			CheckSums(trialContext);
		}

		///<summary>The window opens on the clinic that this computer is set to; the claims are of another one.</summary>
		private static void SelectClaims(Form form,params long[] arrayClaimNums) {
			OpenPmsDental.UI.ComboBox comboBoxClinic=Get<OpenPmsDental.UI.ComboBox>(form,"comboClinic");
			comboBoxClinic.SelectedIndices=new List<int> { comboBoxClinic.Items.GetAll<Clinic>().FindIndex(x => x.ClinicNum==Rows.CLINIC) };
			Press(form,"comboClinic_SelectionChangeCommitted");
			GridOD gridOD=Get<GridOD>(form,"gridMain");
			gridOD.SetAll(false);
			for(int i=0;i<gridOD.ListGridRows.Count;i++) {
				gridOD.SetSelected(i,arrayClaimNums.Contains(((ClaimSendQueueItem)gridOD.ListGridRows[i].Tag).ClaimNum));
			}
			if(gridOD.SelectedIndices.Length!=arrayClaimNums.Length) {
				throw new InvalidOperationException("Insurance Claims does not show the claims of the action.");
			}
		}

		private static void SayMissing(TrialContext trialContext,Form form) {
			foreach(ClaimSendQueueItem claimSendQueueItem in Get<GridOD>(form,"gridMain").ListGridRows.Select(x => (ClaimSendQueueItem)x.Tag).Where(x => x.ClaimNum==trialContext.Keys["claim"])) {
				trialContext.Say("Missing",claimSendQueueItem.MissingData);
				trialContext.Say("Warnings",claimSendQueueItem.Warnings);
			}
		}

		private static void Undo(TrialContext trialContext) {
			InClaims(trialContext,form => {
				DataTable dataTable=Get<DataTable>(form,"_tableHistory");
				for(int i=0;i<dataTable.Rows.Count;i++) {
					if(PIn.Long(dataTable.Rows[i]["ClaimNum"].ToString())==trialContext.Keys["claim"]) {
						Get<GridOD>(form,"gridHistory").SetSelected(i,true);
					}
				}
				Press(form,"Undo_Click");
			});
		}

		///<summary>What Print in the claim's preview does once the printer took the paper (FormClaimPrint.butPrint_Click), then what Insurance Claims does after it (gridMain_CellDoubleClick). No paper
		///is printed here.</summary>
		private static void Print(TrialContext trialContext,string key) {
			long claimNum=trialContext.Keys[key];
			bool isSentBefore=Claims.GetClaim(claimNum).ClaimStatus=="S";//no window receives a claim that was sent already: Edit Claim leaves it out, and Send Claims does not list it
			bool isMarked=MarkPrinted(claimNum);
			if(!isSentBefore && Claims.ReceiveAsNoPaymentIfNeeded(claimNum)) {
				ClaimL.PromptForPrimaryOrSecondaryClaim(ClaimProcs.RefreshForClaim(claimNum));
			}
			trialContext.Say("Marked",isMarked);//said last: the API asks about the next insurance's claim before it writes anything (G15 of claims-move-program.md), the program after it
			SayClaims(trialContext);
			CheckSums(trialContext);
		}

		///<summary>As Print, for two at once: nobody is asked for the second plan's claim.</summary>
		private static void MarkPrintedAndReceived(long claimNum) {
			MarkPrinted(claimNum);
			Claims.ReceiveAsNoPaymentIfNeeded(claimNum);
		}

		private static bool MarkPrinted(long claimNum) {
			Claim claim=Claims.GetClaim(claimNum);
			SecurityLogs.MakeLogEntry(EnumPermType.ClaimSend,claim.PatNum,"Claim printed from Claim Preview window.",claimNum,claim.SecDateTEdit);
			ClaimPrintJob claimPrintJob=new ClaimPrintJob();
			bool isMarked=claimPrintJob.Mark(claimNum,claim.ClaimStatus,claim.PatNum);
			_=ClaimPrintL.FollowAsync(claimPrintJob);
			return isMarked;
		}

		private static void Resend(TrialContext trialContext,string choice) {
			Send(trialContext,() => PressResend(trialContext,choice));
		}

		internal static void PressResend(TrialContext trialContext,string choice) {
			Edit(trialContext,form => {
				On(trialContext,nameof(FormClaimResend),formClaimResend => Press(formClaimResend,choice),"butSend_Click");
				Press(form,"butResend_Click");
			},"");
		}

		private static void SendAll(TrialContext trialContext,params string[] arrayKeys) {
			Send(trialContext,() => InClaims(trialContext,form => {
				SelectClaims(form,arrayKeys.Select(x => trialContext.Keys[x]).ToArray());
				Press(form,"SendEclaimsToClearinghouse",trialContext.Keys["clearinghouse"]);
			}));
		}

		///<summary>Runs the send with the program as the sender, into the action's folder, and says what the file has. The notes of the computer about its sends go to that folder, too, and not to
		///those of this Windows user's own program.</summary>
		private static void Send(TrialContext trialContext,Action action) {
			string folderFiles=Path.Combine(trialContext.Folder,FOLDER);
			string folderNotes=Path.Combine(trialContext.Folder,"notes");
			Directory.CreateDirectory(folderFiles);
			string folderCurrent=Environment.CurrentDirectory;
			Func<bool>? funcOld=ApiClaims.FuncIsSendingTheApisOverride;
			Func<LegacySendJournal>? funcJournalOld=LegacySender.FuncMakeJournalForTests;
			ApiClaims.FuncIsSendingTheApisOverride=() => false;
			LegacySender.FuncMakeJournalForTests=() => new LegacySendJournal(folderNotes,"trial",TimeProvider.System);
			try {
				Environment.CurrentDirectory=trialContext.Folder;
				action();
			}
			finally {
				Environment.CurrentDirectory=folderCurrent;
				ApiClaims.FuncIsSendingTheApisOverride=funcOld;
				LegacySender.FuncMakeJournalForTests=funcJournalOld;
			}
			foreach(string path in Directory.GetFiles(folderFiles,"*",SearchOption.AllDirectories).OrderBy(x => x,StringComparer.Ordinal)) {
				trialContext.Say("File "+Path.GetFileName(path),GetComparable(trialContext,File.ReadAllText(path)));
			}
		}

		///<summary>The file without its times and with the names of the rows in place of their numbers.</summary>
		private static string GetComparable(TrialContext trialContext,string text) {
			List<string> listSegments=new List<string>();
			foreach(string segment in text.Replace("\r","").Replace("\n","").Split('~').Where(x => x!="")) {
				string[] arrayElements=segment.Split('*');
				if(arrayElements[0]=="ISA") {
					arrayElements[10]="(time)";
				}
				else if(arrayElements[0].In("GS","BHT")) {
					arrayElements[5]="(time)";
				}
				for(int i=1;i<arrayElements.Length;i++) {
					foreach(KeyValuePair<string,long> key in trialContext.Keys.OrderByDescending(x => x.Value)) {
						if(arrayElements[i].Length>2) {//a small number is an amount or a count
							arrayElements[i]=arrayElements[i].Replace(POut.Long(key.Value),"{"+key.Key+"}");
						}
					}
				}
				listSegments.Add(string.Join("*",arrayElements));
			}
			return string.Join("~",listSegments);
		}
		#endregion What a click does
	}
}
