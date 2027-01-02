// What staff can change in Edit Claim Procedure when it is opened from a payment window goes with the payment, and what the payment has no place for can't be changed there (docs/port-notes/CLAIMS-MOVE-13.md, "What a
// payment doesn't send"). Every field that the window lets a person change is changed, one at a time, and what the payment sends is compared with what it sends without the change, so a field added to the window later is
// held to it too. On this run's scratch database; nothing is sent. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Windows.Forms;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using UnitTestsCore;
using Rig=BPAYTests.LedgerWindowRig;

namespace BPAYTests {
	[TestClass]
	public class PaymentRowFieldsTests {
		private Patient _patient=null!;
		private ClaimProc _claimProc=null!;
		///<summary>Of the last Work: a status was chosen, and the payment doesn't say it.</summary>
		private bool _isStatusLost;

		[TestInitialize]
		public void TestInitialize() {
			BPayDb.Begin();
			BPayDb.LogInWith(Enum.GetValues(typeof(EnumPermType)).Cast<EnumPermType>().Where(x => x!=EnumPermType.None && x!=EnumPermType.AdjustmentTypeDeny && !GroupPermissions.IsReserved(x)).ToArray());
			_patient=BPayDb.CreatePatient("RowFields");
			InsuranceInfo insuranceInfo=InsuranceT.AddInsurance(_patient,"Example Carrier "+Guid.NewGuid().ToString("N").Substring(0,6));
			Procedure procedure=BPayDb.CreateProcedure(_patient,ProcStat.C,600);
			long claimNum=ClaimT.CreateClaim(new List<Procedure> { procedure },insuranceInfo,"P","ROW"+_patient.PatNum).ClaimNum;
			_claimProc=ClaimProcs.RefreshForClaim(claimNum).Single();
			DefT.CreateDefinition(DefCat.ClaimPaymentTracking,"Tracking "+_patient.PatNum);
			ProviderT.CreateProvider("R"+_patient.PatNum);
			Cache.Refresh(InvalidType.Defs,InvalidType.Providers);
		}

		///<summary>The row as the payment window hands it over.</summary>
		private ClaimProc MakeRow(string payment) {
			ClaimProc claimProc=_claimProc.Copy();
			claimProc.Status=payment=="Preauthorization" ? ClaimProcStatus.Preauth : ClaimProcStatus.Received;
			claimProc.DateCP=DateTime.Today;
			claimProc.PayPlanNum=987654321;//so that its box is ticked, and can be cleared without a payment plan
			if(payment=="By Total") {
				claimProc.ClaimProcNum=0;
				claimProc.ProcNum=0;
				ClaimsPaymentRouted.TagNewRow(claimProc,"total",ClaimsPaymentRouted.NewRowTotal);
			}
			return claimProc;
		}

		private static string GetSent(string payment,ClaimProc claimProc,ClaimProc claimProcOld) {
			List<ClaimProc> listClaimProcs=new List<ClaimProc> { claimProc };
			List<ClaimProc> listClaimProcsOld=new List<ClaimProc> { claimProcOld };
			return JsonSerializer.Serialize(payment=="ERA" ? ClaimsPaymentRouted.MakeEraPaymentEntry(new EraClaimPayRouted(),listClaimProcs,listClaimProcsOld)
				: ClaimsPaymentRouted.MakePaymentEntry(payment=="By Total" ? ClaimsPaymentRouted.ModeByTotal : ClaimsPaymentRouted.ModeByProcedure,listClaimProcs,null,listClaimProcsOld));
		}

		///<summary>Opens the window as the payment window does. funcChange: false when the window took the change back. Answers what the payment sends then, null when it was taken back.</summary>
		private string? Work(string payment,Func<Form,bool> funcChange) {
			ClaimProc claimProc=MakeRow(payment);
			ClaimProc claimProcOld=claimProc.Copy();
			string? sent=null;
			List<string> listMessages=Rig.Run(() => {
				Family family=Patients.GetFamily(_patient.PatNum);
				List<InsSub> listInsSubs=InsSubs.RefreshForFam(family);
				List<ClaimProcHist>? listClaimProcHistsLoop=null;
				FormClaimProc formClaimProc=new FormClaimProc(claimProc,null,family,_patient,InsPlans.RefreshForSubList(listInsSubs),null,ref listClaimProcHistsLoop,PatPlans.Refresh(_patient.PatNum),false,listInsSubs) {
					IsInClaim=true,AreInsPlansOfClaim=true,IsLogTheApis=true,IsOpenedFromEraClaimPay=payment=="ERA" };
				Rig.WithOpen(formClaimProc,() => {
					if(!funcChange(formClaimProc)) {
						return;
					}
					Rig.Call(formClaimProc,"butSave_Click");
					Assert.AreEqual(DialogResult.OK,formClaimProc.DialogResult,"Not saved.");
					sent=GetSent(payment,claimProc,claimProcOld);
					_isStatusLost=claimProc.Status!=claimProcOld.Status && !sent.Contains("\"Status\":\""+claimProc.Status+"\"",StringComparison.Ordinal);//left out, the payment makes the row received
				});
			});
			return sent;
		}

		private static IEnumerable<Control> GetFields(Control parent) {
			foreach(Control control in parent.Controls) {
				bool isField=control is TextBoxBase textBoxBase && !textBoxBase.ReadOnly || control is OpenPmsDental.UI.ComboBox || control is OpenPmsDental.UI.CheckBox || control is CheckBox
					|| control is RadioButton { AutoCheck:true } || control is ListControl;
				if(!control.Visible || !control.Enabled) {
					continue;
				}
				if(isField) {
					yield return control;
					continue;
				}
				foreach(Control controlIn in GetFields(control)) {
					yield return controlIn;
				}
			}
		}

		///<summary>The handler that the designer named for the control, when there is one.</summary>
		private static void Raise(Form form,Control control,string eventName) {
			if(form.GetType().GetMethod(control.Name+"_"+eventName,BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public)!=null) {
				Rig.Call(form,control.Name+"_"+eventName);
			}
		}

		[TestMethod]
		[DataRow("By Procedure")]
		[DataRow("By Total")]
		[DataRow("Preauthorization")]
		[DataRow("ERA")]
		public void WhatCanBeChanged_GoesWithThePayment(string payment) {
			List<(string name,int option)> listChanges=new List<(string,int)>();
			string? sentUnchanged=Work(payment,form => {
				foreach(Control control in GetFields(form)) {
					if(control is OpenPmsDental.UI.ComboBox comboBox) {
						List<int> listOptions=Enumerable.Range(0,comboBox.Items.Count).Where(x => x!=comboBox.SelectedIndex).ToList();
						Assert.AreNotEqual(0,listOptions.Count,control.Name+" has nothing to choose.");
						listChanges.AddRange((control.Name=="comboStatus" ? listOptions : listOptions.Take(1)).Select(x => (control.Name,x)));
						continue;
					}
					listChanges.Add((control.Name,0));
				}
				return true;
			});
			Assert.IsNotNull(sentUnchanged);
			List<string> listLost=new List<string>();
			List<string> listSent=new List<string>();
			foreach((string name,int option) in listChanges) {
				string? sent=Work(payment,form => {
					Control control=GetFields(form).Single(x => x.Name==name);
					switch(control) {
						case OpenPmsDental.UI.ComboBox comboBox:
							comboBox.SelectedIndex=option;
							Raise(form,control,"SelectionChangeCommitted");
							return comboBox.SelectedIndex==option;
						case OpenPmsDental.UI.CheckBox checkBox:
							checkBox.Checked=!checkBox.Checked;
							bool isChecked=checkBox.Checked;
							Raise(form,control,"Click");
							return checkBox.Checked==isChecked;
						case ValidDate _:
							control.Text=DateTime.Today.AddDays(-3).ToShortDateString();
							break;
						case ValidNum _:
							control.Text="37";
							break;
						case ValidDouble _:
							control.Text="12.34";
							break;
						case TextBoxBase _:
							control.Text="D9999";
							break;
						default:
							Assert.Fail("How is "+name+" changed? "+control.GetType());
							break;
					}
					Raise(form,control,"Leave");
					return true;
				});
				if(sent==null) {
					continue;//the window took it back
				}
				(sent==sentUnchanged || _isStatusLost ? listLost : listSent).Add(name+(option==0 ? "" : " "+option));
			}
			Assert.AreEqual("",string.Join(", ",listLost),"Changed in the window, and lost with the payment: "+string.Join(", ",listLost));
			CollectionAssert.IsSubsetOf(payment=="ERA" ? new[] { "textInsPayAmt","textWriteOff","textRemarks","textAllowedOverride" } : new[] { "textInsPayAmt","textWriteOff","textRemarks","checkPayPlan" },
				listSent,string.Join(", ",listSent));
		}

		///<summary>The reason stands where the fields are. Opened to save by itself, as from Edit Claim, the window is as it was.</summary>
		[TestMethod]
		public void TheReason_StandsInTheWindow() {
			string GetLocked(Form form) => string.Join(" ",new[] { "textCopayOverride","textPercentOverride" }.Where(x => Rig.Get<TextBoxBase>(form,x).ReadOnly)
				.Concat(new[] { "comboStatus","checkPayPlan" }.Where(x => !Rig.Get<Control>(form,x).Enabled)));
			int CountReasons(Control parent) => parent.Controls.Cast<Control>().Sum(x => (x.Visible && x.Text==FormClaimProc.TextChangeInEditClaim ? 1 : 0)+CountReasons(x));
			Work("By Procedure",form => { Assert.AreEqual(("textCopayOverride textPercentOverride",1),(GetLocked(form),CountReasons(form))); return false; });
			Work("By Total",form => { Assert.AreEqual(0,CountReasons(form),"The estimate isn't shown for a total payment."); return false; });
			Work("ERA",form => { Assert.AreEqual(("textCopayOverride textPercentOverride comboStatus checkPayPlan",3),(GetLocked(form),CountReasons(form))); return false; });
			List<string> listMessages=Rig.Run(() => {
				Family family=Patients.GetFamily(_patient.PatNum);
				List<InsSub> listInsSubs=InsSubs.RefreshForFam(family);
				List<ClaimProcHist>? listClaimProcHistsLoop=null;
				FormClaimProc formClaimProc=new FormClaimProc(MakeRow("By Procedure"),null,family,_patient,InsPlans.RefreshForSubList(listInsSubs),null,ref listClaimProcHistsLoop,PatPlans.Refresh(_patient.PatNum),true,listInsSubs) {
					IsInClaim=true };
				Rig.WithOpen(formClaimProc,() => Assert.AreEqual(("",0),(GetLocked(formClaimProc),CountReasons(formClaimProc))));
			});
		}
	}
}
