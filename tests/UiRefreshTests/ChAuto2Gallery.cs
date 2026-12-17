// The gallery of CH-AUTO-2 (docs/specs/clearinghouse-automation-program.md, part C): the Alerts window as the one work list, as FitGallery draws
// it, only for the states chauto2 (everything, the held delivery selected) and chauto2-mine (Mine ticked, the user's first entry selected): one
// program alert and the sample work list, as the user Sam Rivera (7) linked to the provider DrA (3). The before pictures are drawn from the window
// before CH-AUTO-2 with the same rows (it has no For column and no Mine; Mine is ticked only where the window has it). Nothing is shown; no
// database. Fictional values only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Workflow;

namespace UiRefreshTests {
	///<summary>The gallery's preparation of the Alerts window (FitGallery, after its sample content), and the sample work list the window tests use.
	///</summary>
	public static class ChAuto2Gallery {
		public const string WINDOW="OpenPmsDental.FormAlerts";
		public const string STATE_ALL="chauto2";
		public const string STATE_MINE="chauto2-mine";
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
		private static readonly DateTimeOffset _dateTimeNow=new DateTimeOffset(2026,12,16,17,30,0,TimeSpan.Zero);

		///<summary>What the main window hands the Alerts window, for the user 7 linked to the provider 3.</summary>
		public static AlertListWorkflow MakeWorkflow() {
			return new AlertListWorkflow {
				Access=new WorkflowAccess(new HashSet<string>(ApiOperations.All.Select(x => x.OperationId)),x => true),
				Time=WorkflowTime.FromZoneName("America/Los_Angeles"),
				FuncUserName=x => x==7 ? "Sam Rivera" : "Jordan Lee",
				Caller=MakeCaller(),
			};
		}

		///<summary>The user 7 linked to the provider 3, with the names For shows. CH-AUTO-2's members are set by reflection, so this file also builds
		///on the tree before CH-AUTO-2 for the before pictures.</summary>
		private static AlertRecipientCaller MakeCaller() {
			AlertRecipientCaller alertRecipientCaller=new AlertRecipientCaller(7,new long[0],x => true);
			Type type=typeof(AlertRecipientCaller);
			type.GetProperty("ProvNum")?.SetValue(alertRecipientCaller,3L);
			type.GetProperty("FuncProviderAbbr")?.SetValue(alertRecipientCaller,new Func<long,string>(x => x==3 ? "DrA" : x==4 ? "DrB" : ""));
			type.GetProperty("FuncUserName")?.SetValue(alertRecipientCaller,new Func<long,string>(x => x==7 ? "Sam Rivera" : x==8 ? "Jordan Lee" : ""));
			return alertRecipientCaller;
		}

		///<summary>The sample work list, as listWorkflowAlerts would give it: a held delivery, a mailing to print, an ERA not posted, an unpaid claim's
		///task for Sam Rivera, a procedure waiting for DrA's attachments, an unpaid claim for DrB, and a payer's site that is down (no action).</summary>
		public static List<WorkflowAlert> GetWorkList() {
			return new List<WorkflowAlert> {
				Entry(101,"clearinghouse_delivery.31","A claim is held for a person to send","OpenDelivery",
					new WorkflowAlertActionKeys { DeliveryNum=31,ClaimNum=12,PatNum=5 },null,null,"Error"),
				Entry(102,"clearinghouse_mailing.9","A claim waits to be printed and mailed","OpenMailing",
					new WorkflowAlertActionKeys { MailingNum=9,ClaimNum=14,PatNum=6 },null,null),
				Entry(103,"era_not_posted.44","An ERA is not posted","OpenEra",new WorkflowAlertActionKeys { EtransNum=44 },null,null),
				Entry(104,"unpaid_claim.15","An unpaid claim needs a follow-up","OpenTask",
					new WorkflowAlertActionKeys { TaskNum=70,ClaimNum=15,PatNum=5 },null,7),
				Entry(105,"attachments_needed.88","A procedure waits for its provider's attachments","CompleteAttachments",
					new WorkflowAlertActionKeys { ProcNum=88,PatNum=6 },3,null),
				Entry(106,"unpaid_claim.16","An unpaid claim needs a follow-up","OpenClaim",
					new WorkflowAlertActionKeys { ClaimNum=16,PatNum=8 },4,null),
				new WorkflowAlert { AlertNum=107,Kind="ProviderDown",Severity="Warning",State="Open",Code="site_down.example",Source="clearinghouse",
					Title="A payer's site is not answering",Detail="Claims to it wait and are sent once it answers.",Occurrences=2,
					DateTimeRaised=_dateTimeNow.AddHours(-2),DateTimeLastOccurred=_dateTimeNow.AddMinutes(-10) },
			};
		}

		private static WorkflowAlert Entry(long alertNum,string code,string title,string action,WorkflowAlertActionKeys workflowAlertActionKeys,long? provNum,
			long? userNum,string severity="Warning")
		{
			return new WorkflowAlert { AlertNum=alertNum,Kind="NeedsPerson",Severity=severity,State="Open",Code=code,Source="clearinghouse",Title=title,
				Action=action,ActionKeys=workflowAlertActionKeys,For=provNum==null && userNum==null ? null : new WorkflowAlertFor { ProvNum=provNum,UserNum=userNum },
				Occurrences=1,DateTimeRaised=_dateTimeNow.AddMinutes(-15*alertNum+1500) };
		}

		public static void Prepare(Control root,string window,string state) {
			if(window!=WINDOW || (state!=STATE_ALL && state!=STATE_MINE)) {
				return;
			}
			Form form=root as Form ?? root.FindForm() ?? throw new InvalidOperationException(window+" has no form.");
			Type type=form.GetType();
			type.GetField("ListAlertItems",FLAGS)!.SetValue(form,new List<AlertItem> {
				new AlertItem { AlertItemNum=41,Type=AlertType.Generic,Description="Maintenance due 12/18/2026: Sterilizer spore test",
					Actions=ActionType.MarkAsRead|ActionType.OpenForm,FormToOpen=FormType.FormMaintenanceBoard },
			});
			type.GetField("ListAlertReads",FLAGS)!.SetValue(form,new List<AlertRead>());
			type.GetField("AlertListWorkflow",FLAGS)!.SetValue(form,MakeWorkflow());
			type.GetField("_listWorkflowAlerts",FLAGS)!.SetValue(form,GetWorkList());
			MethodInfo? methodMakeCheckMine=type.GetMethod("MakeCheckMine",FLAGS);//CH-AUTO-2's window only
			if(methodMakeCheckMine!=null) {
				methodMakeCheckMine.Invoke(form,null);
				//Made after FitGallery's 150% font pass: it takes the font of the label beside it, as LayoutManager gives it on screen.
				Control checkMine=(Control)type.GetField("_checkMine",FLAGS)!.GetValue(form)!;
				checkMine.Font=((Control)type.GetField("label1",FLAGS)!.GetValue(form)!).Font;
				if(state==STATE_MINE) {
					checkMine.GetType().GetProperty("Checked")!.SetValue(checkMine,true);
				}
			}
			type.GetMethod("FillGrid",FLAGS)!.Invoke(form,null);
			//The held delivery selected (Open to Claims to Send on its row); with Mine, the user's first entry.
			object grid=type.GetField("gridMain",FLAGS)!.GetValue(form)!;
			int index=state==STATE_MINE ? 0 : 1;
			grid.GetType().GetMethod("SetSelected",new[] { typeof(int),typeof(bool) })!.Invoke(grid,new object[] { index,true });
			type.GetMethod("UpdateButtons",FLAGS)!.Invoke(form,null);
		}
	}
}
