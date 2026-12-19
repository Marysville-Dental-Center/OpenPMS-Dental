// The gallery of ALERT-OPEN (docs/specs/alert-open-targets.md): the Alerts window with a mixed list (claims, an appointment and a patient,
// three setup alerts, a job run, a maintenance reminder, one program alert), as FitGallery draws it, for the states alertopen-all (the All
// tab, the failed delivery selected), alertopen-setup (the Setup tab, the aging alert selected: Preferences, Account - General) and
// alertopen-claims (the Claims tab, the mailing selected). The before pictures are drawn from the window before ALERT-OPEN with the same rows
// (no tabs: the whole list, the same alert selected). Members ALERT-OPEN adds are reached by reflection, so this file also builds on the tree
// before it. Nothing is shown; no database. Fictional values only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Workflow;

namespace UiRefreshTests {
	///<summary>The gallery's preparation of the Alerts window for ALERT-OPEN (FitGallery, after its sample content), and its sample list.</summary>
	public static class AlertOpenGallery {
		public const string WINDOW="OpenPmsDental.FormAlerts";
		public const string STATE_ALL="alertopen-all";
		public const string STATE_SETUP="alertopen-setup";
		public const string STATE_CLAIMS="alertopen-claims";
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
		private static readonly DateTimeOffset _dateTimeNow=new DateTimeOffset(2026,12,19,16,30,0,TimeSpan.Zero);

		public static bool IsState(string window,string state) {
			return window==WINDOW && (state==STATE_ALL || state==STATE_SETUP || state==STATE_CLAIMS);
		}

		///<summary>The program's alert of the list: radiology orders waiting (its window is on Patients and appointments).</summary>
		public static List<AlertItem> GetProgramAlerts() {
			return new List<AlertItem> {
				new AlertItem { AlertItemNum=51,Type=AlertType.RadiologyProcedures,Description="2 orders wait for approval",
					Actions=ActionType.MarkAsRead|ActionType.OpenForm,FormToOpen=FormType.FormRadOrderList },
			};
		}

		///<summary>The API's alerts as listWorkflowAlerts gives them: a failed delivery, a mailing, an acknowledged ERA, an appointment, a patient,
		///three setup alerts (Preferences' aging time, the clearinghouse's login, the front desk PINs), a job's run and a maintenance reminder.
		///</summary>
		public static List<WorkflowAlert> GetWorkflowAlerts() {
			WorkflowAlert workflowAlertEra=Entry(203,"era_not_posted.44","Post the ERA from Example Dental Plan","OpenEra",new WorkflowAlertActionKeys { EtransNum=44 });
			workflowAlertEra.State="Acknowledged";
			workflowAlertEra.DateTimeAcknowledged=_dateTimeNow.AddMinutes(-40);
			workflowAlertEra.AcknowledgedByUserNum=8;
			return new List<WorkflowAlert> {
				Entry(201,"clearinghouse_delivery.31","Claim delivery failed: send it again from Claims to Send","OpenDelivery",
					new WorkflowAlertActionKeys { DeliveryNum=31,ClaimNum=12,PatNum=5 },severity:"Error",provNum:3),
				Entry(202,"clearinghouse_mailing.9","Print and mail the claim: the payer takes no electronic claims","OpenMailing",
					new WorkflowAlertActionKeys { MailingNum=9,ClaimNum=14,PatNum=6 },
					detail:"Print the claim from Claims to Send, To mail, and mail it to the payer.\nThe payer has no electronic claims."),
				workflowAlertEra,
				Entry(204,"insurance_check.appointment.77","Check the patient's insurance before the visit on 12/21/2026","OpenAppointment",
					new WorkflowAlertActionKeys { AptNum=77,PatNum=5 },userNum:7),
				Entry(205,"email_bounced.6","Correct the patient's e-mail address: messages to it are returned","OpenPatient",
					new WorkflowAlertActionKeys { PatNum=6 }),
				Entry(206,"aging_not_run","Set the automated aging time: aging did not run last night","OpenSetup",
					new WorkflowAlertActionKeys { SetupWindow="PreferencesAccount" },severity:"Error",
					detail:"In Preferences, Account - General, set Aging time to a time the server is on.\nBalances were last aged on 12/17/2026."),
				Entry(207,"clearinghouse_login_refused","Check the clearinghouse's login: it refused the connection","OpenSetup",
					new WorkflowAlertActionKeys { SetupWindow="Clearinghouse",ClearinghouseNum=2 }),
				Entry(208,"frontdesk_pin_failures","A front desk PIN was refused 5 times: check the PINs","OpenSetup",
					new WorkflowAlertActionKeys { SetupWindow="FrontDeskDevices" }),
				Entry(209,"job_run_failed.recall_sync","Look at the job's run: Recall Sync failed",null,null,resource:"/workflow/runs/55",jobNum:4),
				Entry(210,"maintenance_due.12","Maintenance due 12/22/2026: compressor filter",null,null,resource:"/maintitems/12"),
			};
		}

		private static WorkflowAlert Entry(long alertNum,string code,string title,string? action,WorkflowAlertActionKeys? workflowAlertActionKeys,
			string severity="Warning",long? provNum=null,long? userNum=null,string detail="",string? resource=null,long? jobNum=null)
		{
			return new WorkflowAlert { AlertNum=alertNum,Kind="NeedsPerson",Severity=severity,State="Open",Code=code,Source="workflow",Title=title,
				Detail=detail,Action=action,ActionKeys=workflowAlertActionKeys,Resource=resource,JobNum=jobNum,
				For=provNum==null && userNum==null ? null : new WorkflowAlertFor { ProvNum=provNum,UserNum=userNum },
				Occurrences=1,DateTimeRaised=_dateTimeNow.AddMinutes(-10*(alertNum-200)-30) };
		}

		public static void Prepare(Control root,string window,string state) {
			if(!IsState(window,state)) {
				return;
			}
			Form form=root as Form ?? root.FindForm() ?? throw new InvalidOperationException(window+" has no form.");
			//As the mocks: the list's and the tabs' text painted at the screen's dpi in a 150% picture (DesignSheetWindows.PaintDpiScale), as
			//Windows draws them on a 150% screen; FitGallery turns both off when its run ends.
			DesignSheetWindows.IsGridPaintedAtDpi=true;
			DesignSheetWindows.IsTabControlPaintedAtDpi=true;
			Type type=form.GetType();
			type.GetField("ListAlertItems",FLAGS)!.SetValue(form,GetProgramAlerts());
			type.GetField("ListAlertReads",FLAGS)!.SetValue(form,new List<AlertRead>());
			type.GetField("AlertListWorkflow",FLAGS)!.SetValue(form,ChAuto2Gallery.MakeWorkflow());
			type.GetField("_listWorkflowAlerts",FLAGS)!.SetValue(form,GetWorkflowAlerts());
			type.GetMethod("MakeCheckMine",FLAGS)!.Invoke(form,null);
			//Made after FitGallery's 150% font pass: it takes the font of the label beside it, as LayoutManager gives it on screen.
			Control checkMine=(Control)type.GetField("_checkMine",FLAGS)!.GetValue(form)!;
			checkMine.Font=((Control)type.GetField("label1",FLAGS)!.GetValue(form)!).Font;
			//ALERT-OPEN's tabs (the window before it has none: the whole list)
			int indexTab=state==STATE_SETUP ? 3 : state==STATE_CLAIMS ? 1 : 0;
			object? tabAlerts=type.GetField("tabAlerts",FLAGS)?.GetValue(form);
			if(tabAlerts!=null) {
				tabAlerts.GetType().GetProperty("SelectedIndex")!.SetValue(tabAlerts,indexTab);
			}
			type.GetMethod("FillGrid",FLAGS)!.Invoke(form,null);
			long alertNumSelected=state==STATE_SETUP ? 206 : state==STATE_CLAIMS ? 202 : 201;
			System.Collections.IList listRows=(System.Collections.IList)type.GetField("_listRows",FLAGS)!.GetValue(form)!;
			int index=0;
			for(int i=0;i<listRows.Count;i++) {
				if(((AlertListRow)listRows[i]!).WorkflowAlert?.AlertNum==alertNumSelected) {
					index=i;
				}
			}
			object grid=type.GetField("gridMain",FLAGS)!.GetValue(form)!;
			grid.GetType().GetMethod("SetSelected",new[] { typeof(int),typeof(bool) })!.Invoke(grid,new object[] { index,true });
			type.GetField("_gridNum",FLAGS)!.SetValue(form,index);
			type.GetMethod("UpdateButtons",FLAGS)!.Invoke(form,null);
		}
	}
}
