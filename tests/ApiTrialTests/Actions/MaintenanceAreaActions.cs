// Routine maintenance of the practice's equipment (docs/specs/maintenance-api.md): the board's items, what was done and the work days. Its direct way is still in the business methods.
// Not to be confused with MaintenanceActions, which is Database Maintenance.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Crud;
using static ApiTrialTests.WindowParts;

namespace ApiTrialTests.Actions {
	public static class MaintenanceAreaActions {
		private const int WORK_WEEK=2|4|8|16|32;

		public static readonly TrialAction[] Actions=new[] {
			#region Items
			Setup("An item with a checklist and results is added",x => { },x => {
				MaintItem maintItem=MaintItems.CreateNew(DateTime.Today);
				EditItem(x,maintItem,true,form => {
					Type(form,"textName","Autoclave spore test");
					Type(form,"textDescription","Run one strip in every load.");
					Get<List<MaintStep>>(form,"_listMaintSteps").AddRange(MakeSteps());
					Get<List<MaintField>>(form,"_listMaintFields").AddRange(MakeFields());
				});
				x.SayKey("The item","maintitem",MaintItemCrud.SelectMany("SELECT * FROM maintitem ORDER BY MaintItemNum DESC LIMIT 1")[0].MaintItemNum);
			}),
			Setup("An item with only a name is added",x => { },x => EditItem(x,MaintItems.CreateNew(DateTime.Today),true,form => Type(form,"textName","Wipe the lamps"))),
			Setup("The schedule of an item is changed",x => ArrangeItem(x),x => EditItem(x,GetItem(x),false,form => {
				Type(form,"textCount","3");
				Type(form,"textLead","5");
				Type(form,"textAnchor",DateTime.Today.AddDays(14).ToShortDateString());
			})),
			Setup("A step is added, one is changed and one is taken away",x => ArrangeItem(x),x => EditItem(x,GetItem(x),false,form => {
				List<MaintStep> listMaintSteps=Get<List<MaintStep>>(form,"_listMaintSteps");
				listMaintSteps.RemoveAt(0);
				listMaintSteps[0].Description="Close the door and wait";
				listMaintSteps.Add(new MaintStep { Description="Write the date on the strip",ImageFileName="" });
			})),
			Setup("The limits of a result are changed, and another result comes first",x => ArrangeItem(x),x => EditItem(x,GetItem(x),false,form => {
				List<MaintField> listMaintFields=Get<List<MaintField>>(form,"_listMaintFields");
				listMaintFields.Single(x => x.FieldType==EnumMaintFieldType.Number).ValueMax=136.5;
				listMaintFields.Reverse();
			})),
			Setup("An item is hidden",x => ArrangeItem(x),x => EditItem(x,GetItem(x),false,form => Get<OpenPmsDental.UI.CheckBox>(form,"checkHidden").Checked=true)),
			Setup("An item is deleted",x => ArrangeItem(x),x => EditItem(x,GetItem(x),false,form => { },"butDelete_Click")),
			Unchanged(Setup("An item with a completion is not deleted",x => ArrangeRecord(x),x => EditItem(x,GetItem(x),false,form => { },"butDelete_Click")),"the window refuses it"),
			Unchanged(Setup("An item is saved without a change",x => ArrangeItem(x),x => EditItem(x,GetItem(x),false,form => { })),"nothing is changed in the window"),
			//The board saves an item whole. The business methods for one part of it go to the operations of their own.
			Setup("One item, its steps and its results are written by themselves",x => { },x => {
				MaintItem maintItem=MakeItem();
				MaintItems.Insert(maintItem);
				MaintSteps.Sync(maintItem.MaintItemNum,MakeSteps());
				MaintFields.Sync(maintItem.MaintItemNum,MakeFields());
				MaintItem maintItemOld=MaintItems.GetOne(maintItem.MaintItemNum);
				MaintItem maintItemNew=maintItemOld.Copy();
				maintItemNew.LeadDays=4;
				x.Say("Changed",MaintItems.Update(maintItemNew,maintItemOld));
				x.Say("Has completions",MaintItems.HasRecords(maintItem.MaintItemNum));
			}),
			Setup("An item is deleted without its window",x => ArrangeItem(x),x => MaintItems.Delete(x.Keys["maintitem"])),
			new TrialAction("An old item is changed",x => { },x => {
				MaintItem maintItemOld=MaintItems.GetOne(x.Keys["maintitem"]);
				MaintItem maintItem=maintItemOld.Copy();
				maintItem.ItemName="Another name";
				maintItem.IntervalCount=Math.Max(1,maintItem.IntervalCount);
				if(maintItem.DateAnchor.Year<1880) {
					maintItem.DateAnchor=DateTime.Today.AddDays(-60);//the window asks for a valid date, too
				}
				MaintItems.SaveSetup(maintItem,maintItemOld,MaintSteps.GetForItem(maintItem.MaintItemNum),MaintFields.GetForItem(maintItem.MaintItemNum),false,false,
					new List<string> { MaintAudit.GetTextEdited(maintItem,MaintItems.DescribeChanges(maintItem,maintItemOld)) });
			}) { KindsOf="maintitem",User=TrialUser.Administrator },
			#endregion Items

			#region What was done
			Record("The check is done, and all is well",x => ArrangeItem(x),x => EditRecord(x,"","1","134.2","Load 7","1",DateTime.Today.AddDays(30))),
			Record("The check is done late, and a result is out of its limits",x => ArrangeItem(x),x => EditRecord(x,"Called the technician.","1","150","","1",DateTime.Today.AddDays(30),
				form => Type(form,"textNote","Two loads were done again.\r\nAsk for a new gasket."))),
			Record("The check is done, one step is left out and an answer fails",x => ArrangeItem(x),x => EditRecord(x,"The strip was thrown away.","0","134","","0",DateTime.MinValue,
				form => Get<List<bool>>(form,"_listStepsDone")[1]=false)),
			Record("The check was done yesterday",x => ArrangeItem(x),x => EditRecord(x,"","1","134","","1",DateTime.Today.AddDays(30),
				form => Type(form,"textDateDone",DateTime.Today.AddDays(-1).ToShortDateString()))),
			Unchanged(Record("A result out of its limits needs what was done about it",x => ArrangeItem(x),x => EditRecord(x,"","1","150","","1",DateTime.MinValue)),"the window refuses it"),
			Record("A completion is corrected",x => ArrangeRecord(x),x => CorrectRecord(x,form => {
				Get<List<string>>(form,"_listFieldValues")[1]="133.5";
				Type(form,"textNote","Read again from the printout.");
			})),
			Record("A corrected completion becomes a failed one",x => ArrangeRecord(x),x => CorrectRecord(x,form => {
				Get<List<string>>(form,"_listFieldValues")[1]="99";
				Type(form,"textCorrective","The load was done again.");
			})),
			Unchanged(Record("A completion is corrected without a change",x => ArrangeRecord(x),x => CorrectRecord(x,form => { })),"nothing is changed in the window"),
			Record("The history and the board are shown after a completion",x => ArrangeRecord(x),x => {
				EditRecord(x,"","1","134.2","Load 8","1",DateTime.Today.AddDays(30));
				List<MaintRecord> listMaintRecords=MaintRecords.GetForDateRange(DateTime.Today.AddDays(-60),DateTime.Today,x.Keys["maintitem"]);
				x.Say("In the history",string.Join("; ",listMaintRecords.Select(y => y.DateDone.ToString("yyyy-MM-dd")+" "+y.DateDue.ToString("yyyy-MM-dd")+" "+y.IsFlagged+" "+y.Note)));
				x.Say("Their values",string.Join("; ",MaintRecordValues.GetForRecords(listMaintRecords.Select(y => y.MaintRecordNum).ToList()).Select(y => y.Label+"="+y.ValueText+" "+y.IsFlagged)));
				List<MaintItem> listMaintItems=MaintItems.GetAll(includeHidden:true).FindAll(y => y.MaintItemNum==x.Keys["maintitem"]);
				List<MaintBoardRow> listMaintBoardRows=MaintBoard.GetRows(listMaintItems,MaintRecords.GetForItems(listMaintItems.Select(y => y.MaintItemNum).ToList()),DateTime.Today,
					MaintWorkDays.GetCalendar(DateTime.Today));
				x.Say("On the board",string.Join("; ",listMaintBoardRows.Select(y => y.MaintItem.ItemName+" "+y.DateDue.ToString("yyyy-MM-dd")+" "+y.Status)));
			}),
			#endregion What was done

			#region Work days
			Setup("The practice works on Saturdays too",ArrangeWorkDays,x => EditWorkDays(x,"checkSat",true)),
			Setup("The practice is closed on Fridays",ArrangeWorkDays,x => EditWorkDays(x,"checkFri",false)),
			#endregion Work days
		};

		#region Rows
		private static TrialAction Setup(string name,Action<TrialContext> arrange,Action<TrialContext> act) {
			return new TrialAction(name,arrange,act) { User=TrialUser.Administrator,Permission=EnumPermType.MaintenanceSetup };
		}

		private static TrialAction Record(string name,Action<TrialContext> arrange,Action<TrialContext> act) {
			return new TrialAction(name,arrange,act) { User=TrialUser.Administrator,Permission=EnumPermType.MaintenanceRecord };
		}

		private static TrialAction Unchanged(TrialAction trialAction,string why) {
			trialAction.ChangesNothing=why;
			return trialAction;
		}

		private static MaintItem MakeItem() {
			return new MaintItem { ItemName="Autoclave check",Description="Every month.",ScheduleType=EnumMaintScheduleType.Interval,IntervalCount=1,IntervalUnit=EnumMaintIntervalUnit.Months,
				DateAnchor=DateTime.Today.AddDays(-60),LeadDays=2 };
		}

		private static List<MaintStep> MakeSteps() {
			return new[] { "Clean the seal","Close the door","Run the test load" }.Select(x => new MaintStep { Description=x,ImageFileName="" }).ToList();
		}

		private static List<MaintField> MakeFields() {
			return new List<MaintField> {
				new MaintField { FieldName="Strip",FieldType=EnumMaintFieldType.PassFail,Unit="",IsRequired=true },
				new MaintField { FieldName="Temperature",FieldType=EnumMaintFieldType.Number,Unit="C",HasMin=true,ValueMin=132,HasMax=true,ValueMax=137.5 },
				new MaintField { FieldName="Load",FieldType=EnumMaintFieldType.Text,Unit="" },
				new MaintField { FieldName="Door closes",FieldType=EnumMaintFieldType.YesNo,Unit="",FailingAnswer=EnumMaintFailingAnswer.No },
			};
		}

		private static void ArrangeItem(TrialContext trialContext) {
			MaintItem maintItem=MakeItem();
			maintItem.SecUserNumEntry=Security.CurUser.UserNum;
			trialContext.Keys["maintitem"]=MaintItems.Insert(maintItem);
			MaintSteps.Sync(maintItem.MaintItemNum,MakeSteps());
			MaintFields.Sync(maintItem.MaintItemNum,MakeFields());
		}

		private static void ArrangeRecord(TrialContext trialContext) {
			ArrangeItem(trialContext);
			long maintItemNum=trialContext.Keys["maintitem"];
			List<MaintRecordValue> listMaintRecordValues=MaintSteps.GetForItem(maintItemNum).Select(x => MaintValues.CreateStepValue(x,true)).ToList();
			string[] arrayValues=new[] { "1","134","Load 6","1" };
			listMaintRecordValues.AddRange(MaintFields.GetForItem(maintItemNum).Select((x,i) => MaintValues.CreateFieldValue(x,arrayValues[i])));
			trialContext.Keys["maintrecord"]=MaintRecords.Insert(new MaintRecord { MaintItemNum=maintItemNum,DateDone=DateTime.Today.AddDays(-30),DateDue=DateTime.Today.AddDays(-30),Note="As usual",
				CorrectiveActions="" },listMaintRecordValues);
		}

		private static void ArrangeWorkDays(TrialContext trialContext) {
			ForkSettings.ClearCache();//a save through the API leaves this process the days of before, and the line of the Audit Trail names them
			MaintWorkDays.SaveWeekdays(WORK_WEEK);
		}

		private static MaintItem GetItem(TrialContext trialContext) {
			return MaintItems.GetOne(trialContext.Keys["maintitem"]);
		}
		#endregion Rows

		#region Clicks
		private static void EditItem(TrialContext trialContext,MaintItem maintItem,bool isNew,Action<Form> action,string close="butSave_Click") {
			trialContext.Windows[nameof(FormMaintItemEdit)]=form => {
				action(form);
				Press(form,close);
			};
			using FormMaintItemEdit formMaintItemEdit=new FormMaintItemEdit(maintItem,isNew);
			trialContext.Say("Closed with",formMaintItemEdit.ShowDialog());
		}

		///<summary>What was done: every step ticked, then the four results; dateDue none for MinValue.</summary>
		private static void EditRecord(TrialContext trialContext,string corrective,string strip,string temperature,string load,string door,DateTime dateDue,Action<Form>? action=null) {
			trialContext.Windows[nameof(FormMaintRecordEdit)]=form => {
				List<bool> listStepsDone=Get<List<bool>>(form,"_listStepsDone");
				for(int i=0;i<listStepsDone.Count;i++) {
					listStepsDone[i]=true;
				}
				Set(form,"_listFieldValues",new List<string> { strip,temperature,load,door });
				action?.Invoke(form);
				Press(form,"SetCorrectiveControls");
				if(corrective!="") {
					Type(form,"textCorrective",corrective);
				}
				Press(form,"butSave_Click");
			};
			using FormMaintRecordEdit formMaintRecordEdit=new FormMaintRecordEdit(GetItem(trialContext),dateDue,DateTime.Today);
			trialContext.Say("Closed with",formMaintRecordEdit.ShowDialog());
		}

		private static void CorrectRecord(TrialContext trialContext,Action<Form> action) {
			trialContext.Windows[nameof(FormMaintRecordEdit)]=form => {
				action(form);
				Press(form,"butSave_Click");
			};
			using FormMaintRecordEdit formMaintRecordEdit=new FormMaintRecordEdit(GetItem(trialContext),MaintRecords.GetOne(trialContext.Keys["maintrecord"]));
			trialContext.Say("Closed with",formMaintRecordEdit.ShowDialog());
		}

		private static void EditWorkDays(TrialContext trialContext,string checkBox,bool isChecked) {
			trialContext.Windows[nameof(FormMaintWorkDays)]=form => {
				Get<OpenPmsDental.UI.CheckBox>(form,checkBox).Checked=isChecked;
				Press(form,"butSave_Click");
			};
			using FormMaintWorkDays formMaintWorkDays=new FormMaintWorkDays();
			trialContext.Say("Closed with",formMaintWorkDays.ShowDialog());
			trialContext.Say("Work days",MaintWorkDays.GetWeekdays());
		}
		#endregion Clicks
	}
}
