// Statements, invoices, dunning messages, e-bills, late charges, the stored aging and the Create List of Billing (docs/port-notes/SP-STMT.md, which also names the operations that are read, not run).
// The windows and business methods still have the program's own way beside the API's, so nothing had to be taken from the commit before 4182fed91. Nothing is printed, mailed or sent.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.PatientsArea;
using OpenPmsDentalBusiness.Crud;
using UnitTestsCore;
using static ApiTrialTests.WindowParts;
using ApiWorkflow=OpenPmsDentalBusiness.Api.Workflow.ApiWorkflow;
using Dunning=OpenPmsDentalBusiness.Dunning;
using Ebill=OpenPmsDentalBusiness.Ebill;
using PayPlan=OpenPmsDentalBusiness.PayPlan;
using PayPlanCharge=OpenPmsDentalBusiness.PayPlanCharge;
using Statement=OpenPmsDentalBusiness.Statement;
using StatementProd=OpenPmsDentalBusiness.StatementProd;

namespace ApiTrialTests.Actions {
	public static class StatementsActions {
		private const string FILLING="D2392";
		///<summary>Another clinic of the start than Rows.CLINIC.</summary>
		private static long GetOtherClinic() {
			return Clinics.GetDeepCopy(true).Where(x => x.ClinicNum!=Rows.CLINIC).Min(x => x.ClinicNum);
		}

		public static readonly TrialAction[] Actions=new[] {
			#region Statements of a patient
			new TrialAction("A statement is made in the account",ArrangeAccount,x => InAccount(x,account => {
				Options(x,form => Type(form,"textNote","Please call with questions.\r\n(503) 555-0100"));
				Press(account,"menuItemStatementMore_Click");
				KeepPdf(x);
			})) { Permission=EnumPermType.AccountModule },
			new TrialAction("A statement with a note of one line is made in the account",ArrangeAccount,x => InAccount(x,account => {
				Options(x,form => Type(form,"textNote","Please call with questions."));
				Press(account,"menuItemStatementMore_Click");
			})) { Permission=EnumPermType.AccountModule },
			new TrialAction("A statement with a note of two lines says nothing of ways to pay",ArrangeAccount,x => InAccount(x,account => {
				Options(x,form => {
					Check(form,"checkHidePayment");
					Type(form,"textNote","Please call with questions.\r\n(503) 555-0100");
				});
				Press(account,"menuItemStatementMore_Click");
				KeepPdf(x);
			})) { Permission=EnumPermType.AccountModule },
			PrintNotes("a paragraph",GetWords(60)),
			PrintNotes("two bold lines","","Line one in bold.\r\nLine two in bold."),
			PrintNotes("a note over two pages",GetLines(45)),
			PrintAppointments("one appointment",14),
			PrintAppointments("two appointments",14,28),
			new TrialAction("A statement of one patient for the last 45 days",ArrangeAccount,x => InAccount(x,account => {
				Options(x,form => {
					Check(form,"checkSinglePatient");
					Press(form,"checkSinglePatient_Click");
					Check(form,"checkHidePayment");
					Press(form,"but45days_Click");
					Type(form,"textNoteBold","Second request");
				});
				Press(account,"menuItemStatementMore_Click");
			})) { Permission=EnumPermType.AccountModule },
			new TrialAction("The note of an unsent statement is changed in the Billing List",x => {
				ArrangeAccount(x);
				AddStatement(x,"statement");
			},x => EditStatement(x,form => {
				Type(form,"textNote","Another note");
				Get<OpenPmsDental.UI.ListBox>(form,"listMode").SetSelectedEnum(StatementMode.Mail);
			},isFromBilling:true)) { Permission=EnumPermType.Billing },
			new TrialAction("A statement is drawn for a patient whose account nobody opened since the last change",x => {
				ArrangeNotAged(x);
				AddStatement(x,"statement");
			},x => EditStatement(x,form => { })) { Permission=EnumPermType.AccountModule },
			new TrialAction("Two statements are changed at once in the Billing List",x => {
				ArrangeAccount(x);
				AddStatement(x,"statement");
				AddStatement(x,"second",statement => statement.Note="Of the second");
			},x => {
				x.Windows[nameof(FormStatementOptions)]=form => {
					Type(form,"textNoteBold","Please pay by the end of the month.");
					Press(form,"butSave_Click");
				};
				using FormStatementOptions formStatementOptions=new FormStatementOptions(true) { ListStatements=new List<Statement> { GetStatement(x),GetStatement(x,"second") } };
				x.Say("Closed with",formStatementOptions.ShowDialog());
			}) { Permission=EnumPermType.Billing },
			new TrialAction("A statement is marked sent",x => {
				ArrangeAccount(x);
				AddStatement(x,"statement");
			},x => Statements.MarkSent(x.Keys["statement"],DateTime.Today)) { Permission=EnumPermType.AccountModule },
			new TrialAction("The box Sent is taken off a statement with a document",ArrangeFiled,TakeSentOff) { Permission=EnumPermType.AccountModule,User=TrialUser.Administrator },
			new TrialAction("The box Sent is taken off by who may not delete images",ArrangeFiled,TakeSentOff) { Permission=EnumPermType.AccountModule },
			new TrialAction("A statement with a document is deleted",ArrangeFiled,x => EditStatement(x,form => { },close:"butDelete_Click")) { Permission=EnumPermType.AccountModule,User=TrialUser.Administrator },
			new TrialAction("A statement is deleted by who may not delete images",ArrangeFiled,x => EditStatement(x,form => { },close:"butDelete_Click")) { Permission=EnumPermType.AccountModule },
			new TrialAction("Unsent statements are deleted in the Billing List",x => {
				ArrangeAccount(x);
				AddStatement(x,"statement");
				AddStatement(x,"second");
			},x => {
				x.Say("Deleted",Statements.DeleteAllUnsent(new List<long> { x.Keys["statement"],x.Keys["second"] }));
				string logText=Statements.GetLogTextDeleteAllUnsent();
				if(logText!="") {//as the window does when it closes
					SecurityLogs.MakeLogEntry(EnumPermType.Accounting,0,logText);
				}
			}) { Permission=EnumPermType.Billing },
			new TrialAction("The document of a statement is deleted in Imaging",ArrangeFiled,x => {
				Patient patient=Patients.GetPat(x.Keys["patient"]);
				ImageStore.DeleteDocuments(new List<Document> { Documents.GetByNum(x.Keys["document"]) },ImageStore.GetPatientFolder(patient,ImageStore.GetPreferredAtoZpath()));
				Statements.DetachDocFromStatements(x.Keys["document"]);//after the delete: the API refuses it for a document that is still there
			}) { Permission=EnumPermType.AccountModule,User=TrialUser.Administrator },
			new TrialAction("An old statement is opened and saved",x => { },x => {
				Statement statement=GetStatement(x);
				x.Keys["patient"]=statement.PatNum;
				statement.Note+="Another note";//longer each time: the kinds of one row come one after the other
				Statements.Update(statement);
			}) { Permission=EnumPermType.AccountModule,KindsOf="statement" },
			#endregion Statements of a patient

			#region Invoices and limited statements
			new TrialAction("An invoice for a procedure and an adjustment",ArrangeAccount,x => InAccount(x,account => {
				Options(x,form => { });
				Select(account,x.Keys["filling"],x.Keys["adjustment"]);
				Press(account,"menuItemInvoice_Click");
			})) { Permission=EnumPermType.AccountModule },
			new TrialAction("An invoice is closed with Cancel",ArrangeAccount,x => InAccount(x,account => {
				x.Windows[nameof(FormStatementOptions)]=form => form.DialogResult=DialogResult.Cancel;
				Select(account,x.Keys["filling"]);
				Press(account,"menuItemInvoice_Click");
			})) { Permission=EnumPermType.AccountModule,ChangesNothing="the invoice is taken away again, and its procedure is free" },
			new TrialAction("An invoice is deleted",x => {
				ArrangeAccount(x);
				AddStatement(x,"statement",statement => {
					statement.IsInvoice=true;
					statement.InsEst=-10;
				});
				DataCore.NonQ("UPDATE procedurelog SET StatementNum="+POut.Long(x.Keys["statement"])+" WHERE ProcNum="+POut.Long(x.Keys["filling"]));
				DataCore.NonQ("UPDATE adjustment SET StatementNum="+POut.Long(x.Keys["statement"])+" WHERE AdjNum="+POut.Long(x.Keys["adjustment"]));
			},x => EditStatement(x,form => { },close:"butDelete_Click")) { Permission=EnumPermType.AccountModule },
			new TrialAction("A limited statement for a procedure and a payment",ArrangeAccount,x => InAccount(x,account => {
				Options(x,form => Type(form,"textNote","Only the filling"));
				Select(account,x.Keys["filling"],x.Keys["payment"]);
				Press(account,"menuItemLimited_Click");
			})) { Permission=EnumPermType.AccountModule },
			new TrialAction("A statement with a lab fee, and one more whose procedure is deleted",x => {
				ArrangeAccount(x);
				ArrangeLabs(x);
			},x => InAccount(x,account => {
				Options(x,form => { });
				Press(account,"menuItemStatementMore_Click");
			})) { Permission=EnumPermType.AccountModule },
			new TrialAction("A limited statement for a lab fee without its procedure",x => {
				ArrangeAccount(x);
				ArrangeLabs(x);
			},x => InAccount(x,account => {
				Options(x,form => { });
				Select(account,x.Keys["lab"],x.Keys["payment"]);
				Press(account,"menuItemLimited_Click");
			})) { Permission=EnumPermType.AccountModule },
			new TrialAction("A limited statement for two of a family",x => {
				ArrangeAccount(x);
				x.Keys["member"]=Rows.NewPatient(fName:"Casey",guarantor:x.Keys["patient"]).PatNum;
				x.Keys["cleaning"]=NewWork(x.Keys["member"],"D1110",95,20);
				ServedBefore.ShowAccount(x.Keys["patient"]);
			},x => InAccount(x,account => {
				Options(x,form => { });
				Select(account,x.Keys["filling"],x.Keys["cleaning"]);
				Press(account,"menuItemLimited_Click");
			},isFamily:true)) { Permission=EnumPermType.AccountModule },
			#endregion Invoices and limited statements

			#region Late charges
			//Part of the save of an adjustment, so the right to make one is enough for the API; the window of late charges asks for more.
			new TrialAction("A late charge is put on what a statement showed",ArrangeProducts,x => StatementProds.UpdateLateChargeAdjNumForMany(x.Keys["late"],
				new List<long> { x.Keys["filling"] },new List<long> { x.Keys["adjustment"] },new List<long>(),DateTime.Today.AddDays(-10))) { Permission=EnumPermType.AdjustmentCreate,User=TrialUser.Administrator },
			new TrialAction("A late charge is deleted",x => {
				ArrangeProducts(x);
				DataCore.NonQ("UPDATE statementprod SET LateChargeAdjNum="+POut.Long(x.Keys["late"])+" WHERE StatementNum="+POut.Long(x.Keys["statement"]));
				DataCore.NonQ("DELETE FROM adjustment WHERE AdjNum="+POut.Long(x.Keys["late"]));//the program deletes it first
			},x => StatementProds.UpdateLateChargeAdjNumForMany(0,x.Keys["late"])) { Permission=EnumPermType.AdjustmentEdit,User=TrialUser.Administrator },
			#endregion Late charges

			#region Dunning messages and e-bills
			FromBilling("A dunning message is added",x => { },x => EditDunning(x,new Dunning { ClinicNum=-2 },true,form => {
				Get<RadioButton>(form,"radio60").Checked=true;
				Get<RadioButton>(form,"radioN").Checked=true;
				Type(form,"textDaysInAdvance","5");
				Type(form,"textDunMessage","Your account is past due.\r\nPlease call us.");
				Type(form,"textMessageBold","PAST DUE");
				Type(form,"textEmailSubject","Your statement");
				Type(form,"textEmailBody","Your statement is attached.");
			})),
			FromBilling("A dunning message is changed",ArrangeDunning,x => EditDunning(x,DunningCrud.SelectOne(x.Keys["dunning"]),false,form => {
				Get<RadioButton>(form,"radio90").Checked=true;
				Type(form,"textDunMessage","");
			})),
			FromBilling("A dunning message is deleted",ArrangeDunning,x => EditDunning(x,DunningCrud.SelectOne(x.Keys["dunning"]),false,form => { },"butDelete_Click")),
			new TrialAction("An old dunning message is changed",x => { },x => EditDunning(x,DunningCrud.SelectOne(x.Keys["dunning"]),false,form => Type(form,"textMessageBold","New words"))) {
				Permission=EnumPermType.Billing,
				KindsOf="dunning" },
			FromBilling("The e-bill settings of a clinic are added",x => ArrangeEbills(x,false),x => SyncEbills(x,list => list.Add(new Ebill { ClinicNum=Rows.CLINIC,ClientAcctNumber="EX-200",ElectUserName="",
				ElectPassword="",PracticeAddress=EbillAddress.ClinicPhysical,RemitAddress=EbillAddress.ClinicBilling }))),
			FromBilling("The e-bill settings of a clinic are changed",x => ArrangeEbills(x,true),x => SyncEbills(x,list => {
				Ebill ebill=list.Single(y => y.EbillNum==x.Keys["ebill"]);
				ebill.ClientAcctNumber="";
				ebill.RemitAddress=EbillAddress.PracticePayTo;
			})),
			FromBilling("The e-bill settings of a clinic are deleted",x => ArrangeEbills(x,true),x => SyncEbills(x,list => list.RemoveAll(y => y.EbillNum==x.Keys["ebill"]))),
			#endregion Dunning messages and e-bills

			#region Aging
			new TrialAction("The aging of a family",ArrangeNotAged,x => {
				Ledgers.ComputeAging(x.Keys["patient"],DateTime.Today);
				SayAging(x);
			}) { Permission=EnumPermType.AccountModule },
			new TrialAction("The aging of two families",x => {
				ArrangeNotAged(x);
				x.Keys["second"]=Rows.NewPatient("Another","Chris").PatNum;
				NewWork(x.Keys["second"],"D1110",95,70);
			},x => {
				Ledgers.ComputeAging(new List<long> { x.Keys["patient"],x.Keys["second"] },DateTime.Today);
				SayAging(x);
			}) { Permission=EnumPermType.AccountModule },
			new TrialAction("The aging of everybody",x => {
				ArrangeNotAged(x);
				SetNotAgedToday();
			},x => {
				RunAging();
				SayAging(x);
			}) { Permission=EnumPermType.AccountModule },
			#endregion Aging

			#region Create List
			Billing("Create List with the options as they open",x => ArrangeBilling(x),x => {
				CreateList(x,form => { });
				SayWhoIsLeftOut(x);
			}),
			Billing("Create List with a dunning message for old balances",x => {
				ArrangeBilling(x);
				ArrangeDunning(x);
			},x => CreateList(x,form => Type(form,"textNote","Thank you."))),
			Billing("Create List for each of two clinics by its own defaults",x => {
				ArrangeBilling(x);
				Patient patient=Rows.NewPatient("Elsewhere","Alex");
				DataCore.NonQ("UPDATE patient SET ClinicNum="+POut.Long(GetOtherClinic())+",BillingType="+POut.Long(patient.BillingType)+" WHERE PatNum="+POut.Long(patient.PatNum));
				x.Keys["elsewhere"]=patient.PatNum;
				ProcedureT.CreateProcedure(Patients.GetPat(patient.PatNum),FILLING,ProcStat.C,"3",210,DateTime.Today.AddDays(-40),clinicNum:GetOtherClinic(),surf:"MO");
				foreach((PrefName name,string value) in new[] { (PrefName.BillingDefaultsNote,"From the other clinic"),(PrefName.BillingExcludeLessThan,"50") }) {
					DataCore.NonQ("INSERT INTO clinicpref (ClinicNum,PrefName,ValueString) VALUES ("+POut.Long(GetOtherClinic())+",'"+name+"','"+POut.String(value)+"')");
				}
				ClinicPrefs.RefreshCache();
			},x => CreateList(x,form => {
				ComboBoxClinicPicker comboBoxClinicPicker=Get<ComboBoxClinicPicker>(form,"comboClinic");
				comboBoxClinicPicker.ListClinicNumsSelected=new List<long> { Rows.CLINIC,GetOtherClinic() };
				Press(form,"ComboClinic_SelectionChangeCommitted");
				Check(form,"checkUseClinicDefaults");
			})),
			Billing("Create List for All clinics: a message of one clinic is on no statement of another",x => {
				ArrangeBilling(x);
				ArrangeDunning(x);
				Patient patient=Rows.NewPatient("Elsewhere","Alex");
				DataCore.NonQ("UPDATE patient SET ClinicNum="+POut.Long(GetOtherClinic())+" WHERE PatNum="+POut.Long(patient.PatNum));
				x.Keys["elsewhere"]=patient.PatNum;
				ProcedureT.CreateProcedure(Patients.GetPat(patient.PatNum),FILLING,ProcStat.C,"3",210,DateTime.Today.AddDays(-40),clinicNum:GetOtherClinic(),surf:"MO");
				x.Keys["dunningOther"]=DunningCrud.Insert(new Dunning { ClinicNum=GetOtherClinic(),AgeAccount=30,InsIsPending=YN.Unknown,DunMessage="From the other clinic.",MessageBold="",EmailSubject="",EmailBody="" });
			},x => CreateList(x,form => {
				Get<ComboBoxClinicPicker>(form,"comboClinic").IsAllSelected=true;
				Press(form,"ComboClinic_SelectionChangeCommitted");
			})),
			Billing("Create List for a family with a balance only by its payment plan",x => {
				SetBillingPreferences();
				Prefs.UpdateInt(PrefName.PayPlansVersion,(int)PayPlanVersions.DoNotAge);
				Prefs.RefreshCache();
				x.Keys["patient"]=Rows.NewPatient("Plan","Jamie").PatNum;
				ArrangePlan(x);
			},x => CreateList(x,form => { })),
			Billing("Create List for balances over 30 days, without those whose insurance is pending",x => {
				ArrangeBilling(x);
				x.Keys["recent"]=Rows.NewPatient("Recent","Sam").PatNum;
				NewWork(x.Keys["recent"],"D1110",95,3);
			},x => CreateList(x,form => {
				Get<OpenPmsDental.UI.ComboBox>(form,"comboAge").SelectedIndex=1;
				Check(form,"checkExcludeInsPending");
				Press(form,"checkExcludeInsPending_Click");
				Check(form,"checkExcludeIfProcs");
				Type(form,"textExcludeLessThan","20");
			})),
			#endregion Create List
		};

		public static readonly TrialRace[] Races=new[] {
			new TrialRace("Two people make an invoice of the same procedure",ArrangeAccount,Invoice,Invoice,x => {
				x.Say("Invoices",DataCore.GetTable("SELECT COUNT(*) FROM statement WHERE IsInvoice=1 AND PatNum="+POut.Long(x.Keys["patient"])).Rows[0][0]);
				x.Say("On an invoice",DataCore.GetTable("SELECT COUNT(*) FROM procedurelog INNER JOIN statement ON statement.StatementNum=procedurelog.StatementNum WHERE ProcNum="
					+POut.Long(x.Keys["filling"])).Rows[0][0]);
			}) { Permission=EnumPermType.AccountModule },
		};

		private static TrialAction Billing(string name,Action<TrialContext> arrange,Action<TrialContext> act) {
			return new TrialAction(name,arrange,act) { Permission=EnumPermType.Billing };
		}

		///<summary>A window that Billing and Billing's Defaults open too, which ask Billing alone.</summary>
		private static TrialAction FromBilling(string name,Action<TrialContext> arrange,Action<TrialContext> act) {
			return new TrialAction(name,arrange,act) { Permission=EnumPermType.Billing };
		}

		#region Rows
		private static long NewWork(long patNum,string code,double fee,int daysAgo) {
			Patient patient=Patients.GetPat(patNum);
			return ProcedureT.CreateProcedure(patient,code,ProcStat.C,code==FILLING ? "3" : "",fee,DateTime.Today.AddDays(-daysAgo),provNum:patient.PriProv,clinicNum:Rows.CLINIC,
				surf:code==FILLING ? "MO" : "").ProcNum;
		}

		///<summary>A patient with a filling of 200.00, a discount of 10.00 and a payment of 50.00, not aged yet.</summary>
		private static void ArrangeNotAged(TrialContext trialContext) {
			Patient patient=ClaimsWindows.NewOpenedPatient();
			trialContext.Keys["patient"]=patient.PatNum;
			trialContext.Keys["filling"]=NewWork(patient.PatNum,FILLING,200,40);
			trialContext.Keys["adjustment"]=AdjustmentT.MakeAdjustment(patient.PatNum,-10,DateTime.Today.AddDays(-30),DateTime.Today.AddDays(-30),provNum:patient.PriProv,
				adjType:Defs.GetDefsForCategory(DefCat.AdjTypes,true).First(x => x.ItemValue=="-").DefNum,clinicNum:Rows.CLINIC).AdjNum;
			trialContext.Keys["payment"]=PaymentT.MakePayment(patient.PatNum,50,DateTime.Today.AddDays(-20),provNum:patient.PriProv,
				payType:Defs.GetDefsForCategory(DefCat.PaymentTypes,true).First().DefNum,clinicNum:Rows.CLINIC).PayNum;
		}

		private static void ArrangeAccount(TrialContext trialContext) {
			ArrangeNotAged(trialContext);
			ServedBefore.ShowAccount(trialContext.Keys["patient"]);
			Ledgers.ComputeAging(trialContext.Keys["patient"],DateTime.Today);
		}

		///<summary>The lab's fee of the filling, and that of a procedure that was deleted since: it is owed all the same.</summary>
		private static void ArrangeLabs(TrialContext trialContext) {
			long patNum=trialContext.Keys["patient"];
			long procNumDeleted=NewWork(patNum,FILLING,150,15);
			trialContext.Keys["lab"]=NewWork(patNum,"D1110",30,18);
			trialContext.Keys["lab_alone"]=NewWork(patNum,"D1110",25,15);
			DataCore.NonQ("UPDATE procedurelog SET ProcStatus=6 WHERE ProcNum="+POut.Long(procNumDeleted));
			DataCore.NonQ("UPDATE procedurelog SET ProcNumLab="+POut.Long(trialContext.Keys["filling"])+" WHERE ProcNum="+POut.Long(trialContext.Keys["lab"]));
			DataCore.NonQ("UPDATE procedurelog SET ProcNumLab="+POut.Long(procNumDeleted)+" WHERE ProcNum="+POut.Long(trialContext.Keys["lab_alone"]));
			Ledgers.ComputeAging(patNum,DateTime.Today);
		}

		private static void AddStatement(TrialContext trialContext,string key,Action<Statement>? change=null) {
			Statement statement=new Statement { PatNum=trialContext.Keys["patient"],DateSent=DateTime.Today.AddDays(-20),DateRangeFrom=DateTime.Today.AddDays(-60),DateRangeTo=DateTime.Today,
				Mode_=StatementMode.InPerson,Note="As agreed",NoteBold="",Intermingled=true,IsBalValid=true,BalTotal=140,EmailSubject="",EmailBody="" };
			change?.Invoke(statement);
			trialContext.Keys[key]=StatementCrud.Insert(statement);
		}

		///<summary>A sent statement, with a small file as its document.</summary>
		private static void ArrangeFiled(TrialContext trialContext) {
			ArrangeAccount(trialContext);
			string path=System.IO.Path.Combine(trialContext.Folder,"statement.pdf");
			System.IO.File.WriteAllText(path,"%PDF-1.4\n%%EOF\n");
			Document document=ImageStore.Import(path,Defs.GetDefsForCategory(DefCat.ImageCats,true).First().DefNum,Patients.GetPat(trialContext.Keys["patient"]));
			trialContext.Keys["document"]=document.DocNum;
			AddStatement(trialContext,"statement",statement => {
				statement.IsSent=true;
				statement.DocNum=document.DocNum;
			});
		}

		///<summary>A statement sent 20 days ago with the filling and the discount on it, and a late charge.</summary>
		private static void ArrangeProducts(TrialContext trialContext) {
			ArrangeAccount(trialContext);
			AddStatement(trialContext,"statement",statement => statement.IsSent=true);
			foreach((ProductionType productionType,string key) in new[] { (ProductionType.Procedure,"filling"),(ProductionType.Adjustment,"adjustment") }) {
				StatementProdCrud.Insert(new StatementProd { StatementNum=trialContext.Keys["statement"],ProdType=productionType,FKey=trialContext.Keys[key] });
			}
			trialContext.Keys["late"]=AdjustmentT.MakeAdjustment(trialContext.Keys["patient"],5,clinicNum:Rows.CLINIC).AdjNum;
		}

		private static void ArrangeDunning(TrialContext trialContext) {
			DataCore.NonQ("DELETE FROM dunning WHERE DunMessage='It has been a month.'");
			trialContext.Keys["dunning"]=DunningCrud.Insert(new Dunning { ClinicNum=-2,AgeAccount=30,InsIsPending=YN.Unknown,DunMessage="It has been a month.",MessageBold="REMINDER",EmailSubject="A reminder",
				EmailBody="Please see the attached statement." });
		}

		private static void ArrangeEbills(TrialContext trialContext,bool isThere) {
			DataCore.NonQ("DELETE FROM ebill WHERE ClinicNum="+POut.Long(Rows.CLINIC));
			if(isThere) {
				trialContext.Keys["ebill"]=EbillCrud.Insert(new Ebill { ClinicNum=Rows.CLINIC,ClientAcctNumber="EX-100",ElectUserName="",ElectPassword="",PracticeAddress=EbillAddress.PracticePhysical,
					RemitAddress=EbillAddress.PracticeBilling });
			}
			Ebills.RefreshCache();
		}

		private static void SetBillingPreferences() {
			DataCore.NonQ("DELETE FROM statement WHERE IsSent=0 AND DateSent=CURDATE()");//of the actions before
			SetNotAgedToday();
		}

		///<summary>A window ages everybody once a day.</summary>
		private static void SetNotAgedToday() {
			Prefs.RefreshCache();//the action before may have aged everybody through the API, and what is in memory already is not written
			Prefs.UpdateString(PrefName.DateLastAging,"");
			Prefs.UpdateString(PrefName.AgingBeginDateTime,"");
			Prefs.RefreshCache();
		}

		private static void ArrangeBilling(TrialContext trialContext) {
			SetBillingPreferences();
			ArrangeNotAged(trialContext);
		}

		///<summary>A crown of 600.00 that is all on a payment plan: the first 100.00 is due, and nothing else is owed.</summary>
		private static void ArrangePlan(TrialContext trialContext) {
			long patNum=trialContext.Keys["patient"];
			long provNum=Patients.GetPat(patNum).PriProv;
			long procNum=NewWork(patNum,"D2740",600,40);
			long payPlanNum=PayPlanCrud.Insert(new PayPlan { PatNum=patNum,Guarantor=patNum,PayPlanDate=DateTime.Today.AddDays(-35),DatePayPlanStart=DateTime.Today.AddDays(-35),PayAmt=100,
				NumberOfPayments=6,CompletedAmt=600,Note="" });
			PayPlanChargeCrud.Insert(new PayPlanCharge { PayPlanNum=payPlanNum,PatNum=patNum,Guarantor=patNum,ChargeDate=DateTime.Today.AddDays(-35),Principal=600,ProvNum=provNum,ProcNum=procNum,
				ClinicNum=Rows.CLINIC,ChargeType=PayPlanChargeType.Credit,Note="" });
			for(int i=0;i<6;i++) {
				PayPlanChargeCrud.Insert(new PayPlanCharge { PayPlanNum=payPlanNum,PatNum=patNum,Guarantor=patNum,ChargeDate=DateTime.Today.AddDays(30*i-29),Principal=100,ProvNum=provNum,
					ClinicNum=Rows.CLINIC,ChargeType=PayPlanChargeType.Debit,Note="" });
			}
		}

		private static Statement GetStatement(TrialContext trialContext,string key="statement") {
			return StatementCrud.SelectOne(trialContext.Keys[key]);
		}
		#endregion Rows

		#region Clicks
		private static void Check(Form form,string box,bool isChecked=true) {
			Get<OpenPmsDental.UI.CheckBox>(form,box).Checked=isChecked;
		}

		private static void Options(TrialContext trialContext,Action<Form> action,string close="butSave_Click") {
			trialContext.Windows[nameof(FormStatementOptions)]=form => {
				action(form);
				Press(form,close);
			};
		}

		private static void EditStatement(TrialContext trialContext,Action<Form> action,string close="butSave_Click",bool isFromBilling=false) {
			Options(trialContext,action,close);
			using FormStatementOptions formStatementOptions=new FormStatementOptions(isFromBilling) { StatementCur=GetStatement(trialContext) };
			trialContext.Say("Closed with",formStatementOptions.ShowDialog());
		}

		private static void TakeSentOff(TrialContext trialContext) {
			EditStatement(trialContext,form => {
				Check(form,"checkIsSent",false);
				Press(form,"checkIsSent_Click");
				Type(form,"textNote","Corrected");
			});
		}

		private static void InAccount(TrialContext trialContext,Action<ControlAccount> action,bool isFamily=false) {
			using Form form=new Form { ShowInTaskbar=false };
			using ControlAccount controlAccount=new ControlAccount { Dock=DockStyle.Fill };
			form.Controls.Add(controlAccount);
			form.CreateControl();
			_=controlAccount.Handle;
			controlAccount.InitializeOnStartup();
			if(isFamily) {
				typeof(ControlAccount).GetMethod("ModuleSelected",BindingFlags.Instance|BindingFlags.NonPublic,null,new[] { typeof(long),typeof(bool) },null)!
					.Invoke(controlAccount,new object[] { trialContext.Keys["patient"],true });
				WindowParts.WaitForReads();
			}
			else {
				controlAccount.ModuleSelected(trialContext.Keys["patient"]);
				WindowParts.WaitForReads();
			}
			WaitForAging(controlAccount);
			action(controlAccount);
			WaitForAging(controlAccount);
		}

		///<summary>Marks rows of the account by the key of the procedure, adjustment or payment.</summary>
		private static void Select(ControlAccount controlAccount,params long[] arrayKeys) {
			DataTable dataTable=Get<DataSet>(controlAccount,"_dataSetMain").Tables["account"]!;
			GridOD gridOD=Get<GridOD>(controlAccount,"gridAccount");
			gridOD.SetAll(false);
			int count=0;
			for(int i=0;i<dataTable.Rows.Count;i++) {
				if(new[] { "ProcNum","AdjNum","PayNum" }.Any(x => dataTable.Rows[i][x].ToString()!="0" && arrayKeys.Contains(PIn.Long(dataTable.Rows[i][x].ToString())))) {
					gridOD.SetSelected(i,true);
					count++;
				}
			}
			if(count!=arrayKeys.Length) {
				throw new InvalidOperationException(count+" of "+arrayKeys.Length+" rows are in the account.");
			}
		}

		private static void Invoice(TrialContext trialContext) {
			InAccount(trialContext,account => {
				Options(trialContext,form => { });
				Select(account,trialContext.Keys["filling"]);
				Press(account,"menuItemInvoice_Click");
			});
		}

		private static void EditDunning(TrialContext trialContext,Dunning dunning,bool isNew,Action<Form> action,string close="butSave_Click") {
			trialContext.Windows[nameof(FormDunningEdit)]=form => {
				action(form);
				Press(form,close);
			};
			using FormDunningEdit formDunningEdit=new FormDunningEdit(dunning) { IsNew=isNew };
			trialContext.Say("Closed with",formDunningEdit.ShowDialog());
		}

		///<summary>Electronic Billing's Save, without the sign-ins.</summary>
		private static void SyncEbills(TrialContext trialContext,Action<List<Ebill>> change) {
			Ebills.RefreshCache();
			List<Ebill> listEbills=Ebills.GetDeepCopy();
			change(listEbills);
			trialContext.Say("Changed",Ebills.Sync(listEbills,Ebills.GetDeepCopy()));
		}

		private static void SayAging(TrialContext trialContext) {
			foreach(string key in new[] { "patient","second" }.Where(x => trialContext.Keys.ContainsKey(x))) {
				Patient patient=Patients.GetPat(trialContext.Keys[key]);
				trialContext.Say(key,patient.Bal_0_30+" "+patient.Bal_31_60+" "+patient.Bal_61_90+" "+patient.BalOver90+" "+patient.BalTotal+" "+patient.InsEst+" "+patient.PayPlanDue);
			}
		}

		///<summary>Direct as Create List does it: the lines of the Audit Trail, the day of the aging, and the other computers told of it.</summary>
		private static void RunAging() {
			if(PatientCalls.IsDirect()) {
				bool isAged=BillingL.RunAgingEnterprise(new SendStatementsIO { Source=nameof(FormBillingOptions),FuncComputeAging=x => {
					Ledgers.ComputeAging(0,x);
					return true;
				},ActionPrompt=(prompt,_) => throw new InvalidOperationException(prompt) });
				if(!isAged) {
					throw new InvalidOperationException("The aging did not run.");
				}
				return;
			}
			AccountModuleAgingRun accountModuleAgingRun=ApiStatements.StartAging(AgingRunWhen.Always,x => true)??throw new InvalidOperationException("The aging did not start.");
			accountModuleAgingRun=ApiStatements.WaitForAgingRun(accountModuleAgingRun,null,TimeSpan.FromSeconds(0.5),new System.Threading.CancellationTokenSource(TimeSpan.FromMinutes(2)).Token);
			string failure=ApiStatements.GetAgingRunFailureText(accountModuleAgingRun);
			if(failure!="") {
				throw new InvalidOperationException(failure);
			}
		}

		private static void CreateList(TrialContext trialContext,Action<Form> action) {
			trialContext.Windows[nameof(FormBillingOptions)]=form => {
				action(form);
				Press(form,"butCreate_Click");
			};
			using FormBillingOptions formBillingOptions=new FormBillingOptions();
			trialContext.Say("Closed with",formBillingOptions.ShowDialog());
			trialContext.Say("Statements",DataCore.GetTable("SELECT COUNT(*) FROM statement WHERE IsSent=0").Rows[0][0]);
			foreach(string key in new[] { "patient","elsewhere","recent" }.Where(x => trialContext.Keys.ContainsKey(x))) {
				trialContext.Say("Statements of "+key,DataCore.GetTable("SELECT COUNT(*) FROM statement WHERE IsSent=0 AND PatNum="+POut.Long(trialContext.Keys[key])).Rows[0][0]);
				trialContext.Say("Its notes",string.Join(" / ",DataCore.GetTable("SELECT Note,NoteBold FROM statement WHERE IsSent=0 AND PatNum="+POut.Long(trialContext.Keys[key])).Rows.OfType<DataRow>()
					.Select(x => x["Note"]+" "+x["NoteBold"])));
			}
		}

		///<summary>What the API tells staff of the guarantors who have another guarantor (the start's middle one, and the two who are each other's): the alert, and the run's item of each. The
		///program says nothing. Not asked for somebody of one clinic only: the list that they make is for that clinic, and none of the three is in it.</summary>
		private static void SayWhoIsLeftOut(TrialContext trialContext) {
			if(Security.CurUser.ClinicIsRestricted) {
				return;
			}
			if(PatientCalls.IsDirect()) {
				trialContext.Say("The alert","");
				return;
			}
			ApiWorkflow apiWorkflow=new ApiWorkflow(ApiConnection.GetSession(),new ApiETags(),ApiConnection.GetCapabilities());
			trialContext.Say("The alert",string.Join(" / ",apiWorkflow.ListAlerts().Items.Where(x => x.Code=="guarantor_chains")
				.Select(x => x.State+": "+x.Title+": "+x.Detail+" ["+DescribeReferences(x.References)+"]")));
			foreach(long patNum in new long[] { 7000602,7000608,7000609 }) {
				trialContext.Say("The run says of "+patNum,string.Join(" / ",apiWorkflow.ListHistory(patNum,0).Items.Where(x => x.Step=="LeftOut").OrderByDescending(x => x.RunItemNum).Take(1)
					.Select(x => x.Outcome+", "+x.Reason+": "+x.ReasonDetail+" ["+DescribeReferences(x.References)+"]")));
			}
		}

		private static string DescribeReferences(List<ApiRecordReference>? listApiRecordReferences) {
			return string.Join(", ",(listApiRecordReferences??new List<ApiRecordReference>()).Select(x => x.Kind+" "+x.Num+" "+x.Name));
		}

		///<summary>A statement with these notes, whose PDF is kept to be looked at.</summary>
		private static TrialAction PrintNotes(string what,string note,string noteBold="") {
			return new TrialAction("The notes on paper: "+what,ArrangeAccount,x => InAccount(x,account => {
				Options(x,form => {
					Type(form,"textNote",note);
					Type(form,"textNoteBold",noteBold);
				});
				Press(account,"menuItemStatementMore_Click");
				KeepPdf(x,what.Replace(' ','-').Replace(",","")+"-");
			})) { Permission=EnumPermType.AccountModule };
		}

		///<summary>A statement of a patient with appointments in so many days, whose PDF is kept: a heading and a line for each.</summary>
		private static TrialAction PrintAppointments(string what,params int[] arrayDays) {
			return new TrialAction("The notes on paper: "+what,x => {
				ArrangeAccount(x);
				Patient patient=Patients.GetPat(x.Keys["patient"]);
				foreach(int days in arrayDays) {
					AppointmentT.CreateAppointment(patient.PatNum,DateTime.Today.AddDays(days).AddHours(9),Rows.GetOperatory().OperatoryNum,patient.PriProv,clinicNum:Rows.CLINIC);
				}
			},x => InAccount(x,account => {
				Options(x,form => { });
				Press(account,"menuItemStatementMore_Click");
				KeepPdf(x,what.Replace(' ','-')+"-");
			})) { Permission=EnumPermType.AccountModule };
		}

		///<summary>One paragraph of numbered words, to see which of them a page has.</summary>
		private static string GetWords(int count) {
			return string.Join(" ",Enumerable.Range(1,count).Select(x => "word"+x.ToString(CultureInfo.InvariantCulture)));
		}

		private static string GetLines(int count) {
			return string.Join("\r\n",Enumerable.Range(1,count).Select(x => "Line "+x.ToString(CultureInfo.InvariantCulture)+" of the note."));
		}

		///<summary>For somebody who wants to look at the two sides' files: copies the patient's last statement to the folder that OPMS_API_TRIAL_KEEP names. Does nothing without it.</summary>
		private static void KeepPdf(TrialContext trialContext,string prefix="") {
			string? folder=Environment.GetEnvironmentVariable("OPMS_API_TRIAL_KEEP");
			if(string.IsNullOrEmpty(folder)) {
				return;
			}
			DataTable table=DataCore.GetTable("SELECT DocNum FROM statement WHERE DocNum>0 AND PatNum="+POut.Long(trialContext.Keys["patient"])+" ORDER BY StatementNum DESC LIMIT 1");
			Document document=Documents.GetByNum(PIn.Long(table.Rows[0]["DocNum"].ToString()));
			string pathFrom=ImageStore.GetFilePath(document,ImageStore.GetPatientFolder(Patients.GetPat(document.PatNum),ImageStore.GetPreferredAtoZpath()));
			File.Copy(pathFrom,Path.Combine(folder,prefix+(PatientCalls.IsDirect() ? "direct-" : "routed-")+document.DocNum+Path.GetExtension(pathFrom)),overwrite:true);
		}
		#endregion Clicks
	}
}
