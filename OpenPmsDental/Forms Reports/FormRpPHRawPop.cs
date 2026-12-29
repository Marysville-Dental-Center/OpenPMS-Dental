using System;
using System.Data;
using System.Drawing;
using System.Collections;
using System.ComponentModel;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.ReportsArea;
using System.Collections.Generic;
using System.Linq;
using OpenPmsDental.UI;

namespace OpenPmsDental{
///<summary></summary>
	public partial class FormRpPHRawPop : FormODBase {
		private FormQuery FormQuery2;
		private List<Def> _listAdjTypeDefs;

		///<summary></summary>
		public FormRpPHRawPop(){
			InitializeComponent();
			ReportPeriodRows.AddAboveCalendars(this,date1,date2);//RPT-PERIOD: the period row (docs/specs/report-periods.md)
			InitializeLayoutManager();
			Lan.F(this);
		}

		private void FormRpPHRawPop_Load(object sender, System.EventArgs e) {
			DateTime today=DateTime.Today;
			//will start out 1st through 30th of previous month
			date1.SelectionStart=new DateTime(today.Year,today.Month,1).AddMonths(-1);
			date2.SelectionStart=new DateTime(today.Year,today.Month,1).AddDays(-1);
			_listAdjTypeDefs=Defs.GetDefsForCategory(DefCat.AdjTypes,true);
			listAdjType.Items.AddList(_listAdjTypeDefs,x => x.ItemName);
		}

		private void butOK_Click(object sender,System.EventArgs e) {
			if(date2.SelectionStart<date1.SelectionStart) {
				MsgBox.Show(this,"End date cannot be before start date.");
				return;
			}
			if(listAdjType.SelectedIndices.Count==0){
				MessageBox.Show("At least one adjustment type must be selected.");
				return;
			}
			List<long> listAdjTypes=listAdjType.SelectedIndices.Select(x => _listAdjTypeDefs[x].DefNum).ToList();
			if(ReportRuns.IsByApi("RawPopulationData")) {
				if(RawReportL.ShowPopulation(date1.SelectionStart.Date,date2.SelectionStart.Date,listAdjTypes)) {
					DialogResult=DialogResult.OK;
				}
				return;
			}
			ReportSimpleGrid report=new ReportSimpleGrid();
			report.Query=RpPublicHealthRaw.GetPopulationQuery(listAdjTypes,date1.SelectionStart.Date,date2.SelectionStart.Date);
			FormQuery2=new FormQuery(report);
			FormQuery2.textTitle.Text="RawPopulationData"+DateTime.Today.ToString("MMddyyyy");
			//FormQuery2.IsReport=true;
			//FormQuery2.SubmitReportQuery();
			FormQuery2.SubmitQuery();
			FormQuery2.ShowDialog();
			FormQuery2.Dispose();
			DialogResult=DialogResult.OK;
		}

	}
}