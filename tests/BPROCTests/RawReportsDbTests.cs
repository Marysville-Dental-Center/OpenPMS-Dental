// Patients - Raw and Referrals - Raw: the conditions that staff put together, and what the reports find with them. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace BPROCTests {
	[TestClass]
	public class RawReportsDbTests {
		private static readonly DateTime DATE=new DateTime(2005,3,10);
		private string _lName="";

		[TestInitialize]
		public void TestInitialize() {
			ProcDb.Begin();
			_lName="Test"+Guid.NewGuid().ToString("N").Substring(0,8);
		}

		private Patient AddPatient(string fName,DateTime birthdate=default,long billingType=0) {
			return PatientT.CreatePatient(lName:_lName,fName:fName,birthDate:birthdate,billingType:billingType);
		}

		private static void AddProcedure(Patient patient,DateTime date) {
			ProcedureT.CreateProcedure(patient,"D2740",ProcStat.C,"",100,date);
		}

		private static void SetFilter(Form form,string field,string comparison) {
			OpenPmsDental.UI.ComboBox comboBox=WindowRig.Get<OpenPmsDental.UI.ComboBox>(form,"DropListFilter");
			comboBox.SelectedIndex=-1;
			comboBox.SelectedIndex=Enumerable.Range(0,comboBox.Items.Count).Single(x => comboBox.Items.GetTextShowingAt(x)==field);
			if(form is FormRpReferrals) {
				WindowRig.CallWith(form,"DropListFilter_SelectedIndexChanged",EventArgs.Empty);//it answers the user's choice only
			}
			WindowRig.Get<OpenPmsDental.UI.ListBox>(form,"listConditions").SelectedItem=comparison;
		}

		private static void AddText(Form form,string field,string comparison,string text) {
			SetFilter(form,field,comparison);
			WindowRig.Get<TextBox>(form,form is FormRpPatients ? "TextBox" : "textBox").Text=text;
			WindowRig.CallWith(form,"butAddFilter_Click",EventArgs.Empty);
		}

		private static void AddAge(Form form,string comparison,int age) {
			SetFilter(form,"Age",comparison);
			WindowRig.Get<TextBox>(form,"TextValidAge").Text=age.ToString();
			WindowRig.CallWith(form,"butAddFilter_Click",EventArgs.Empty);
		}

		private static void AddDate(Form form,string field,string comparison,DateTime date) {
			SetFilter(form,field,comparison);
			WindowRig.Get<TextBox>(form,"TextDate").Text=date.ToShortDateString();
			WindowRig.CallWith(form,"butAddFilter_Click",EventArgs.Empty);
		}

		private static void AddValues(Form form,string field,string comparison,params string[] arrayTexts) {
			SetFilter(form,field,comparison);
			OpenPmsDental.UI.ListBox listBox=WindowRig.Get<OpenPmsDental.UI.ListBox>(form,form is FormRpPatients ? "listBoxColumns" : "listOptions");
			listBox.SelectedIndices=arrayTexts.Select(x => Enumerable.Range(0,listBox.Items.Count).First(y => listBox.Items.GetTextShowingAt(y)==x)).ToList();
			WindowRig.CallWith(form,"butAddFilter_Click",EventArgs.Empty);
		}

		private static void Delete(Form form,params int[] arrayPlaces) {
			WindowRig.Get<OpenPmsDental.UI.ListBox>(form,"listPrerequisites").SelectedIndices=arrayPlaces.ToList();
			WindowRig.CallWith(form,"butDeleteFilter_Click",EventArgs.Empty);
		}

		///<summary>The first names that Patients - Raw finds, in order, once for each row.</summary>
		private string FindPatients(params Action<Form>[] arrayActions) {
			DataTable table=GetPatients("FName",arrayActions);
			return string.Join(",",table.Select().Select(x => x["FName"].ToString()).OrderBy(x => x,StringComparer.Ordinal));
		}

		private DataTable GetPatients(string column,params Action<Form>[] arrayActions) {
			string query="";
			List<string> listMessages=WindowRig.Run(() => {
				using FormRpPatients formRpPatients=new FormRpPatients();
				AddText(formRpPatients,"LName","=",_lName);
				foreach(Action<Form> action in arrayActions) {
					action(formRpPatients);
				}
				OpenPmsDental.UI.ListBox listBox=WindowRig.Get<OpenPmsDental.UI.ListBox>(formRpPatients,"listPatientSelect");
				listBox.SelectedIndices=Enumerable.Range(0,listBox.Items.Count).Where(x => listBox.Items.GetTextShowingAt(x)==column).ToList();
				query=WindowRig.Get<TextBox>(formRpPatients,"TextSQL").Text;
			});
			Assert.AreEqual("",string.Join("|",listMessages));
			return Reports.GetTable(query);
		}

		#region Several values
		[TestMethod]
		public void Patients_SeveralValues_OneOfThem_OrNoneOfThem() {
			Def[] arrayDefs=new[] { "A","B","C" }.Select(x => DefT.CreateDefinition(DefCat.BillingTypes,_lName+x)).ToArray();
			foreach(Def def in arrayDefs) {
				AddPatient(def.ItemName.Substring(_lName.Length),billingType:def.DefNum);
			}
			Assert.AreEqual("A,B",FindPatients(x => AddValues(x,"BillingType","=",arrayDefs[0].ItemName,arrayDefs[1].ItemName)));
			Assert.AreEqual("C",FindPatients(x => AddValues(x,"BillingType","<>",arrayDefs[0].ItemName,arrayDefs[1].ItemName)));
			//one of the values taken away again, the first and the last; row 0 is the last name
			Assert.AreEqual("B,C",FindPatients(x => AddValues(x,"BillingType","<>",arrayDefs[0].ItemName,arrayDefs[1].ItemName),x => Delete(x,2)));
			Assert.AreEqual("A,C",FindPatients(x => AddValues(x,"BillingType","<>",arrayDefs[0].ItemName,arrayDefs[1].ItemName),x => Delete(x,1)));
			Assert.AreEqual("A",FindPatients(x => AddValues(x,"BillingType","=",arrayDefs[0].ItemName,arrayDefs[1].ItemName,arrayDefs[2].ItemName),x => Delete(x,2,3)));
			Assert.AreEqual("B",FindPatients(x => AddValues(x,"BillingType","=",arrayDefs[0].ItemName,arrayDefs[1].ItemName,arrayDefs[2].ItemName),x => Delete(x,3,1)),"chosen from the last to the first");
		}

		///<summary>Change Row: the condition is in the boxes again, whatever it was made of, and the changed one takes its place.</summary>
		[TestMethod]
		public void AConditionIsChanged() {
			Def[] arrayDefs=new[] { "A","B","C" }.Select(x => DefT.CreateDefinition(DefCat.BillingTypes,_lName+x)).ToArray();
			foreach(Def def in arrayDefs) {
				AddPatient(def.ItemName.Substring(_lName.Length),billingType:def.DefNum);
			}
			void Change(Form form,int place) {
				WindowRig.Get<OpenPmsDental.UI.ListBox>(form,"listPrerequisites").SelectedIndex=place;
				WindowRig.CallWith(form,"butChangeFilter_Click",EventArgs.Empty);
			}
			Assert.AreEqual("B",FindPatients(x => AddText(x,"FName","=","A"),x => {
				Change(x,1);
				TextBox textBox=WindowRig.Get<TextBox>(x,"TextBox");
				Assert.AreEqual("A",textBox.Text);
				Assert.AreEqual("Replace",WindowRig.Get<Control>(x,"butAddFilter").Text);
				Assert.AreEqual(2,WindowRig.Get<OpenPmsDental.UI.ListBox>(x,"listPrerequisites").Items.Count,"It stays until it is replaced.");
				textBox.Text="B";
				WindowRig.CallWith(x,"butAddFilter_Click",EventArgs.Empty);
				Assert.AreEqual(2,WindowRig.Get<OpenPmsDental.UI.ListBox>(x,"listPrerequisites").Items.Count);
				Assert.AreEqual("Add",WindowRig.Get<Control>(x,"butAddFilter").Text);
			}));
			//Two values, two rows: either one stands for both.
			Assert.AreEqual("C",FindPatients(x => AddValues(x,"BillingType","=",arrayDefs[0].ItemName,arrayDefs[1].ItemName),x => {
				Change(x,2);
				OpenPmsDental.UI.ListBox listBox=WindowRig.Get<OpenPmsDental.UI.ListBox>(x,"listBoxColumns");
				Assert.AreEqual(2,listBox.SelectedIndices.Count);
				listBox.SelectedIndices=Enumerable.Range(0,listBox.Items.Count).Where(y => listBox.Items.GetTextShowingAt(y)==arrayDefs[2].ItemName).ToList();
				WindowRig.CallWith(x,"butAddFilter_Click",EventArgs.Empty);
			}));
			//Deleted while it was being changed: the new one is only added.
			Assert.AreEqual("C",FindPatients(x => AddText(x,"FName","=","A"),x => {
				Change(x,1);
				Delete(x,1);
				WindowRig.Get<TextBox>(x,"TextBox").Text="C";
				WindowRig.CallWith(x,"butAddFilter_Click",EventArgs.Empty);
			}));
		}

		[TestMethod]
		public void Referrals_SeveralValues_OneOfThem_OrNoneOfThem() {
			Def[] arrayDefs=new[] { "A","B","C" }.Select(x => DefT.CreateDefinition(DefCat.ProviderSpecialties,_lName+x)).ToArray();
			foreach(Def def in arrayDefs) {
				ReferralT.CreateReferralWithoutRefAttach(0,isHidden:def==arrayDefs[2],lName:_lName,fName:def.ItemName.Substring(_lName.Length),specialty:def.DefNum);
			}
			string Find(params Action<Form>[] arrayActions) {
				string query="";
				List<string> listMessages=WindowRig.Run(() => {
					using FormRpReferrals formRpReferrals=new FormRpReferrals();
					AddText(formRpReferrals,"LName","=",_lName);
					foreach(Action<Form> action in arrayActions) {
						action(formRpReferrals);
					}
					OpenPmsDental.UI.ListBox listBox=WindowRig.Get<OpenPmsDental.UI.ListBox>(formRpReferrals,"listSelect");
					listBox.SelectedIndices=Enumerable.Range(0,listBox.Items.Count).Where(x => listBox.Items.GetTextShowingAt(x)=="FName").ToList();
					query=WindowRig.Get<TextBox>(formRpReferrals,"textSQL").Text;
				});
				Assert.AreEqual("",string.Join("|",listMessages));
				return string.Join(",",Reports.GetTable(query).Select().Select(x => x["FName"].ToString()).OrderBy(x => x,StringComparer.Ordinal));
			}
			Assert.AreEqual("A,B",Find(x => AddValues(x,"Specialty","=",arrayDefs[0].ItemName,arrayDefs[1].ItemName)));
			Assert.AreEqual("C",Find(x => AddValues(x,"Specialty","<>",arrayDefs[0].ItemName,arrayDefs[1].ItemName)));
			Assert.AreEqual("A,C",Find(x => AddValues(x,"Specialty","<>",arrayDefs[0].ItemName,arrayDefs[1].ItemName),x => Delete(x,1)));
			Assert.AreEqual("C",Find(x => AddValues(x,"IsHidden","=","True")));
			Assert.AreEqual("A,B,C",Find(x => AddValues(x,"IsHidden","=","False","True")));
			Assert.AreEqual("",Find(x => AddValues(x,"IsHidden","<>","False","True")));
		}

		///<summary>A bracket in a name is no bracket of a condition.</summary>
		[TestMethod]
		public void Rows_Remove_KeepsTheBracketsOfEachCondition() {
			List<string> listRows=new List<string> { "patient.LName LIKE '%(%'" };
			listRows.AddRange(RawReportConditions.GetRows("patient.Gender","<>",new[] { "0","1","2" }));
			CollectionAssert.AreEqual(new[] { "patient.LName LIKE '%(%'","(patient.Gender <> '0'","AND patient.Gender <> '1'","AND patient.Gender <> '2')" },listRows);
			CollectionAssert.AreEqual(listRows.Skip(1).ToArray(),RawReportConditions.Remove(listRows,new[] { 0 }));
			CollectionAssert.AreEqual(new[] { listRows[0],"(patient.Gender <> '1')" },RawReportConditions.Remove(listRows,new[] { 1,3 }));
			CollectionAssert.AreEqual(new[] { listRows[0] },RawReportConditions.Remove(listRows,new[] { 3,1,2 }));
			Assert.AreEqual("patient.LName LIKE '%(%' AND (patient.Gender <> '0' AND patient.Gender <> '1' AND patient.Gender <> '2')",RawReportConditions.GetWhere(listRows));
		}
		#endregion Several values

		#region Visits
		[TestMethod]
		public void Patients_SeveralConditionsOnAVisit_AllCount() {
			foreach((string fName,int day) in new[] { ("Early",1),("Within",10),("Late",20) }) {
				AddProcedure(AddPatient(fName),new DateTime(2005,3,day));
			}
			foreach(string field in new[] { "First Visit Date","Last Visit Date" }) {
				Assert.AreEqual("Within",FindPatients(x => AddDate(x,field,">=",new DateTime(2005,3,5)),x => AddDate(x,field,"<=",new DateTime(2005,3,15))),field);
				Assert.AreEqual("Late,Within",FindPatients(x => AddDate(x,field,">=",new DateTime(2005,3,5)),x => AddDate(x,field,"<=",new DateTime(2005,3,15)),x => Delete(x,2)),field);
				Assert.AreEqual("Early,Within",FindPatients(x => AddDate(x,field,">=",new DateTime(2005,3,5)),x => AddDate(x,field,"<=",new DateTime(2005,3,15)),x => Delete(x,1)),field);
			}
			Assert.AreEqual("Within",FindPatients(x => AddDate(x,"First Visit Date",">=",new DateTime(2005,3,5)),x => AddDate(x,"Last Visit Date","<=",new DateTime(2005,3,15))));
		}

		[TestMethod]
		public void Patients_ARecallsStatusAndAVisit_IsARowForEachRecall() {
			Def def=DefT.CreateDefinition(DefCat.RecallUnschedStatus,_lName+"R");
			Patient patient=AddPatient("Two");
			AddProcedure(patient,DATE);
			AddProcedure(patient,DATE.AddDays(1));
			foreach(int months in new[] { 3,6 }) {
				RecallT.CreateRecall(patient.PatNum,0,DATE,new Interval(0,0,months,0),def.DefNum);
			}
			Assert.AreEqual("Two,Two",FindPatients(x => AddValues(x,"RecallStatus","=",def.ItemName)));
			Assert.AreEqual("Two,Two",FindPatients(x => AddValues(x,"RecallStatus","=",def.ItemName),x => AddDate(x,"First Visit Date","=",DATE)));
			Assert.AreEqual("Two",FindPatients(x => AddDate(x,"First Visit Date","=",DATE)));
			Assert.AreEqual("Two",FindPatients(x => AddValues(x,"RecallStatus","=",def.ItemName),x => Delete(x,1)),"the condition on the recall is gone");
		}

		[TestMethod]
		public void Patients_AReferralAndAVisit_IsARowForEachReferral() {
			Patient patient=AddPatient("Two");
			AddProcedure(patient,DATE);
			for(int i=0;i<2;i++) {
				RefAttachT.CreateRefAttach(ReferralT.CreateReferralWithoutRefAttach(0,lName:_lName,fName:"R"+i),patient.PatNum,DATE,ReferralType.RefFrom,ReferralToStatus.None);
			}
			Assert.AreEqual("Two,Two",FindPatients(x => AddText(x,"Referred From Provider","=",_lName)));
			Assert.AreEqual("Two,Two",FindPatients(x => AddText(x,"Referred From Provider","=",_lName),x => AddDate(x,"First Visit Date","=",DATE)));
		}

		///<summary>0000-00-00 is in rows of earlier versions.</summary>
		[TestMethod]
		public void Patients_AProcedureWithoutADate_IsNoVisit() {
			foreach(string dateEmpty in new[] { "0001-01-01","0000-00-00" }) {
				_lName="Test"+Guid.NewGuid().ToString("N").Substring(0,8);
				Patient patientSome=AddPatient("Some");
				AddProcedure(patientSome,DATE);
				AddProcedure(patientSome,DATE.AddDays(-1));
				Patient patientNone=AddPatient("None");
				AddProcedure(patientNone,DATE.AddDays(-1));
				DataCore.NonQ("UPDATE procedurelog SET ProcDate='"+dateEmpty+"' WHERE ProcDate="+POut.Date(DATE.AddDays(-1))+" AND PatNum IN("+patientSome.PatNum+","+patientNone.PatNum+")");
				foreach(string field in new[] { "First Visit Date","Last Visit Date","First Complete Proc","Last Complete Proc" }) {
					Assert.AreEqual("Some",FindPatients(x => AddDate(x,field,"=",DATE)),field+" "+dateEmpty);
					Assert.AreEqual("Some",FindPatients(x => AddDate(x,field,"<",DATE.AddDays(1))),field+" "+dateEmpty);
					Assert.AreEqual("Some",FindPatients(x => AddDate(x,field,"<>",DATE.AddDays(1))),field+" "+dateEmpty);
					Assert.AreEqual("Some",FindPatients(x => AddDate(x,field,"LIKE",DATE)),field+" "+dateEmpty);
				}
				foreach(string column in new[] { "First Complete Proc","Last Complete Proc" }) {
					DataTable table=GetPatients(column,x => AddText(x,"FName","=","Some"));
					Assert.AreEqual(DATE,PIn.Date(table.Rows[0][column+" Date"].ToString()),column+" "+dateEmpty);
					table=GetPatients(column,x => AddText(x,"FName","=","None"));
					Assert.AreEqual("",table.Rows[0][column+" Date"].ToString(),column+" "+dateEmpty);
				}
			}
		}
		#endregion Visits

		#region Birth date
		[TestMethod]
		public void Patients_WithoutABirthDate_MeetNoConditionOnIt() {
			AddPatient("Known",new DateTime(1984,1,1));
			AddPatient("Empty");
			Patient patientOld=AddPatient("Zero");
			DataCore.NonQ("UPDATE patient SET Birthdate='0000-00-00' WHERE PatNum="+patientOld.PatNum);
			Assert.AreEqual("Known",FindPatients(x => AddDate(x,"Birthday","LIKE",new DateTime(2005,1,20))),"the month");
			Assert.AreEqual("Known",FindPatients(x => AddDate(x,"Birthday","=",new DateTime(2005,1,1))));
			Assert.AreEqual("Known",FindPatients(x => AddDate(x,"Birthday","<=",new DateTime(2005,1,20))));
			Assert.AreEqual("Known",FindPatients(x => AddDate(x,"Birthday","<>",new DateTime(2005,1,20))));
			Assert.AreEqual("Known",FindPatients(x => AddDate(x,"Birthdate","<",new DateTime(2000,1,1))));
			Assert.AreEqual("Known",FindPatients(x => AddDate(x,"Birthdate","<>",new DateTime(2000,1,1))));
			Assert.AreEqual("Known",FindPatients(x => AddDate(x,"Birthdate","=",new DateTime(1984,1,1))));
			Assert.AreEqual("Known",FindPatients(x => AddDate(x,"Birthdate","LIKE",new DateTime(1984,1,1))));
			foreach(string comparison in new[] { "<",">=","<>" }) {
				Assert.AreEqual(comparison=="<" ? "" : "Known",FindPatients(x => AddAge(x,comparison,3)),"age "+comparison);
			}
		}

		///<summary>A date before 1880 is no date, in the condition on the age too.</summary>
		[TestMethod]
		public void Patients_BornBefore1880_MeetNoConditionOnTheAgeOrTheBirthDate() {
			AddPatient("Before",new DateTime(1879,12,31));
			AddPatient("First",new DateTime(1880,1,1));
			foreach(string comparison in new[] { ">",">=","<>" }) {
				Assert.AreEqual("First",FindPatients(x => AddAge(x,comparison,100)),"age "+comparison);
			}
			Assert.AreEqual("First",FindPatients(x => AddDate(x,"Birthdate","<",new DateTime(2000,1,1))));
		}
		#endregion Birth date
	}
}
