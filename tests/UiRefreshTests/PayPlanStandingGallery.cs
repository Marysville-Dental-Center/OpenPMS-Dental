// PLAN-RECKON (docs/specs/payment-plans-reckoning.md): the two plan windows as FitGallery draws them, with what the server worked out (state planstand-after) and as they are without it (planstand-before): two months of two providers,
// one of them paid in full, one in part, with money that was entered for the other provider; and a plan that is paid ahead (planstand-ahead). Fictional amounts and names only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Windows.Forms;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Ledger;

namespace UiRefreshTests {
	public static class PayPlanStandingGallery {
		public const string WINDOW="OpenPmsDental.FormPayPlan";
		public const string WINDOW_DYNAMIC="OpenPmsDental.FormPayPlanDynamic";
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;

		public static bool IsState(string window,string state) {
			return (window==WINDOW || window==WINDOW_DYNAMIC) && state.StartsWith("planstand-",StringComparison.Ordinal);
		}

		public static void Prepare(Control root,string window,string state) {
			if(!IsState(window,state)) {
				return;
			}
			Form form=root as Form??root.FindForm()??throw new InvalidOperationException(window+" has no form.");
			bool isDynamic=window==WINDOW_DYNAMIC;
			bool isAhead=state=="planstand-ahead";
			PayPlanStandingShown? standing=state=="planstand-before" ? null : isAhead ? MakeAhead(isDynamic) : MakeStanding();
			if(standing==null) {//as wide as before
				form.ClientSize=new System.Drawing.Size(form.ClientSize.Width-(isDynamic ? 48 : 104)*form.DeviceDpi/96,form.ClientSize.Height);
			}
			GridOD gridOD=(GridOD)form.GetType().GetField("gridCharges",FLAGS)!.GetValue(form)!;
			gridOD.BeginUpdate();
			gridOD.Columns.Clear();
			void add(string heading,int width,bool isText=false) {
				gridOD.Columns.Add(isText ? new GridColumn(heading,width) : new GridColumn(heading,width,HorizontalAlignment.Right));
			}
			gridOD.Columns.Add(new GridColumn("Date",71,HorizontalAlignment.Center));
			if(!isDynamic) {
				add("Provider",54,true);
			}
			add("Description",isDynamic ? 140 : 117,true);
			add("Principal",isDynamic ? 75 : 60);
			add("Interest",isDynamic ? 67 : 52);
			add("Due",isDynamic ? 75 : 60);
			add("Payment",isDynamic ? 75 : 60);
			if(!isDynamic) {
				add("Adjustment",72);
			}
			add("Balance",isDynamic ? 70 : 60);
			PayPlanL.AddStandingColumns(gridOD,standing);
			gridOD.ListGridRows.Clear();
			List<GridRow> listGridRows=new List<GridRow>();
			double balance=0;
			void row(string date,string descript,double principal,double paid,long num,bool isCharge=true) {
				balance+=principal-paid;
				GridRow gridRow=new GridRow();
				gridRow.Cells.Add(date);
				if(!isDynamic) {
					gridRow.Cells.Add("DOC1");
				}
				gridRow.Cells.Add(descript);
				gridRow.Cells.Add(isCharge ? principal.ToString("n") : "");
				gridRow.Cells.Add(isCharge ? "0.00" : "");
				gridRow.Cells.Add(isCharge ? principal.ToString("n") : "");
				gridRow.Cells.Add(isCharge ? "" : paid.ToString("n"));
				if(!isDynamic) {
					gridRow.Cells.Add("");
				}
				gridRow.Cells.Add(balance.ToString("f"));
				gridRow.Tag=isCharge ? new PayPlanCharge { PayPlanChargeNum=num,ChargeDate=DateTime.Parse(date,System.Globalization.CultureInfo.InvariantCulture) } : null;
				listGridRows.Add(gridRow);
			}
			row("11/1/2026","#1",100,0,1);
			row("11/3/2026",isDynamic ? "Payment" : "Check #1041 $150.00",0,150,0,isCharge:false);
			row("12/1/2026","#2",100,0,2);
			if(isAhead) {
				row("12/2/2026",isDynamic ? "Payment" : "Check #1055 $200.00",0,200,0,isCharge:false);
			}
			int indexLastDue=listGridRows.Count-1;
			row("2/1/2027","#3",100,0,isDynamic ? 0 : 3);
			row("3/1/2027","#4",100,0,isDynamic ? 0 : 4);
			PayPlanL.SetStanding(listGridRows,standing,isStoredOnly:false);
			listGridRows.ForEach(x => gridOD.ListGridRows.Add(x));
			bool isToMove=standing?.ToMove>0;
			PayPlanL.SetStandingNote(gridOD,standing,indexLastDue,isToMove ? PayPlanStandingWords.GetToMove(standing!.ToMove,"DOC1","DOC2") : "");
			gridOD.EndUpdate();
			Control butMoveMoney=(Control)form.GetType().GetField("butMoveMoney",FLAGS)!.GetValue(form)!;
			butMoveMoney.Text=PayPlanStandingWords.GetButtonMove("DOC2");
			butMoveMoney.Visible=isToMove;
		}

		private static PayPlanInstallmentShown Make(int year,int month,decimal paid,decimal left,bool isToCome,long num) {
			//A dynamic plan's charges to come are not stored, an older plan's are: each line is found by what it has.
			return new PayPlanInstallmentShown { Date=new DateTime(year,month,1),IsToCome=isToCome,Paid=paid,Left=left,ListPayPlanChargeNums=new List<long> { num } };
		}

		private static PayPlanStandingShown MakeStanding() {
			return new PayPlanStandingShown { Due=50,DateOverdueSince=new DateTime(2026,12,1),ToMove=40,ListInstallments=new List<PayPlanInstallmentShown> { Make(2026,11,100,0,false,1),Make(2026,12,50,50,false,2) } };
		}

		private static PayPlanStandingShown MakeAhead(bool isDynamic) {
			PayPlanInstallmentShown february=Make(2027,2,100,0,true,3);
			PayPlanInstallmentShown march=Make(2027,3,50,50,true,4);
			if(isDynamic) {
				february.ListPayPlanChargeNums.Clear();
				march.ListPayPlanChargeNums.Clear();
			}
			return new PayPlanStandingShown { Due=-150,PaidAhead=150,ListInstallments=new List<PayPlanInstallmentShown> { Make(2026,11,100,0,false,1),Make(2026,12,100,0,false,2),february,march } };
		}
	}
}
