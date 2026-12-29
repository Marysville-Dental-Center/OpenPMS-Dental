using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using System.Linq;
using OpenPmsDentalBusiness.Api.InsuranceSetup;

namespace OpenPmsDental{
	/// <summary>
	/// Summary description for FormBasicTemplate.
	/// </summary>
	public partial class FormFeesForIns : FormODBase {
		private List<FeeSched> _listFeeSchedsForType;
		private bool _disableBlueBook;
		private bool _enableBlueBook;
		///<summary>READS-INS: null when the list is read from the database.</summary>
		private ApiListWindow<DataTable> _apiList;
		private int _pagesPrinted;
		private bool _hasHeadingPrinted;
		private int _headingPrintH;
		private List<long> _listFixedBenefitFeeSchedNums;

		///<summary></summary>
		public FormFeesForIns()
		{
			//
			// Required for Windows Form Designer support
			//
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
		}

		private void FormFeesForIns_Load(object sender,EventArgs e) {
			string[] stringArrayEnumNames=Enum.GetNames(typeof(FeeScheduleType));
			for(int i=0;i<stringArrayEnumNames.Length;i++) {
				FeeScheduleType feeSchedType=(FeeScheduleType)i;
				if(feeSchedType==FeeScheduleType.OutNetwork) {
					listType.Items.Add("Out of Network");
				}
				else {
					listType.Items.Add(stringArrayEnumNames[i]);
				}
			}
			_listFixedBenefitFeeSchedNums=FeeScheds.GetListForType(FeeScheduleType.FixedBenefit,includeHidden:true).Select(x => x.FeeSchedNum).ToList();
			listType.SelectedIndex=0;
			ResetSelections();
			FillComboInsPlanTypes();
			SetFilterControlsAndAction(() => FillGrid(),textCarrier,textCarrierNot);
			FillGrid();
		}

		private void ResetSelections(){
			comboFeeSchedWithout.Items.Clear();
			comboFeeSchedWith.Items.Clear();
			comboFeeSchedNew.Items.Clear();
			comboFeeSchedWithout.Items.Add(Lan.g(this,"none"));
			comboFeeSchedWith.Items.Add(Lan.g(this,"none"));
			comboFeeSchedNew.Items.Add(Lan.g(this,"none"));
			comboFeeSchedWithout.SelectedIndex=0;
			comboFeeSchedWith.SelectedIndex=0;
			comboFeeSchedNew.SelectedIndex=0;
			_listFeeSchedsForType=FeeScheds.GetListForType((FeeScheduleType)(listType.SelectedIndex),false);
			for(int i=0;i<_listFeeSchedsForType.Count;i++){
				comboFeeSchedWithout.Items.Add(_listFeeSchedsForType[i].Description);
				comboFeeSchedWith.Items.Add(_listFeeSchedsForType[i].Description);
				comboFeeSchedNew.Items.Add(_listFeeSchedsForType[i].Description);
			}
		}

		private void FillComboInsPlanTypes() {
			comboInsPlanTypeWith.Items.Clear();
			comboInsPlanTypeWith.Items.Add(Lan.g(this,"none"),"none");//"none"
			comboInsPlanTypeWith.Items.Add(Lan.g(this,"PPO Percentage"),"p");//"p"
			comboInsPlanTypeWith.Items.Add(Lan.g(this,"Category Percentage"),"");//""
			//comboInsPlanTypeWith.Items.Add(Lan.g(this,"Capitation (HMO/DMO)"),"c");//"c"
			//comboInsPlanTypeWith.Items.Add(Lan.g(this,"Medicaid or Flat Copay"),"f");//"f"
			comboInsPlanTypeWith.SelectedIndex=0;
			comboInsPlanType.Items.Clear();
			comboInsPlanType.Items.Add(Lan.g(this,"none"),"none");//"none"
			comboInsPlanType.Items.Add(Lan.g(this,"PPO Percentage"),"p");//"p"
			comboInsPlanType.Items.Add(Lan.g(this,"Category Percentage"),"");//""
			//comboInsPlanType.Items.Add(Lan.g(this,"Capitation (HMO/DMO)"),"c");//"c"
			//comboInsPlanType.Items.Add(Lan.g(this,"Medicaid or Flat Copay"),"f");//"f"
			comboInsPlanType.SelectedIndex=0;
		}

		private void listType_Click(object sender,EventArgs e) {
			ResetSelections();
			FillGrid();
		}

		private void FillGrid() {
			long feeSchedWithout=0;
			long feeSchedWith=0;
			string strInsPlanType="none";
			if(comboFeeSchedWithout.SelectedIndex!=0) {
				feeSchedWithout=_listFeeSchedsForType[comboFeeSchedWithout.SelectedIndex-1].FeeSchedNum;
			}
			if(comboFeeSchedWith.SelectedIndex!=0) {
				feeSchedWith=_listFeeSchedsForType[comboFeeSchedWith.SelectedIndex-1].FeeSchedNum;
			}
			if(comboInsPlanTypeWith.SelectedIndex>0) {
				strInsPlanType=comboInsPlanTypeWith.GetSelected<string>();
			}
			if(InsuranceLists.IsOn()) {
				_apiList??=new ApiListWindow<DataTable>(gridMain,LayoutManager,"Plan fee schedules",InsuranceLists.ReadFeeCheck,DrawGrid,ClearGrid,x => ((InsPlanRow)gridMain.ListGridRows[x].Tag).PlanNum,
					isFollowed:true);
				_apiList.Ask(InsuranceLists.AskFeeCheck(textCarrier.Text,textCarrierNot.Text,feeSchedWithout,feeSchedWith,(FeeScheduleType)listType.SelectedIndex,strInsPlanType));
				return;
			}
			DrawGrid(InsPlans.GetListFeeCheck(textCarrier.Text,textCarrierNot.Text,feeSchedWithout,feeSchedWith,
				(FeeScheduleType)listType.SelectedIndex,strInsPlanType));
			gridMain.ScrollValue=0;
		}

		private void ClearGrid() {
			gridMain.BeginUpdate();
			gridMain.ListGridRows.Clear();
			gridMain.EndUpdate();
		}

		///<summary>For what works with all plans of the list, or with those chosen in it: says so and answers true while it is still loading.</summary>
		private bool SayIfLoading() {
			return _apiList!=null && _apiList.SayIfLoading();
		}

		private void DrawGrid(DataTable table) {
			gridMain.BeginUpdate();
			gridMain.Columns.Clear();
			GridColumn col=new GridColumn("Employer",170);
			gridMain.Columns.Add(col);
			col=new GridColumn("Carrier",170);
			gridMain.Columns.Add(col);
			col=new GridColumn("Group#",80);
			gridMain.Columns.Add(col);
			col=new GridColumn("Group Name",100);
			gridMain.Columns.Add(col);
			col=new GridColumn("Plan Type",95);
			gridMain.Columns.Add(col);
			col=new GridColumn("Fee Schedule",90);
			gridMain.Columns.Add(col);
			gridMain.ListGridRows.Clear();
			GridRow row;
			string planType;
			for(int i = 0;i<table.Rows.Count;i++) {
				row=new GridRow();
				row.Tag=new InsPlanRow(table.Rows[i]);
				row.Cells.Add(table.Rows[i]["EmpName"].ToString());
				row.Cells.Add(table.Rows[i]["CarrierName"].ToString());
				row.Cells.Add(table.Rows[i]["GroupNum"].ToString());
				row.Cells.Add(table.Rows[i]["GroupName"].ToString());
				planType=table.Rows[i]["PlanType"].ToString();
				if(planType=="p") {
					//The CopayFeeSched field stores Copay fee schedules and fixed benefit fee schedules.
					if(_listFixedBenefitFeeSchedNums.Contains(PIn.Long(table.Rows[i]["CopayFeeSched"].ToString()))) {
						row.Cells.Add("FixedBenefitPPO");
					}
					else {
						row.Cells.Add("PPO");
					}
				}
				else if(planType=="f") {
					row.Cells.Add("FlatCopay");
				}
				else if(planType=="c") {
					row.Cells.Add("Capitation");
				}
				else {
					row.Cells.Add("Cat%");
				}
				bool isFixedBenefitFeeSched=_listFixedBenefitFeeSchedNums.Contains(PIn.Long(table.Rows[i]["FeeSched"].ToString()));
				bool doAddName=true;
				if((FeeScheduleType)listType.SelectedIndex==FeeScheduleType.CoPay && isFixedBenefitFeeSched) {
					doAddName=false;
				}
				if((FeeScheduleType)listType.SelectedIndex==FeeScheduleType.FixedBenefit && !isFixedBenefitFeeSched) {
					doAddName=false;
				}
				if(doAddName) {
					row.Cells.Add(table.Rows[i]["FeeSchedName"].ToString());
				}
				gridMain.ListGridRows.Add(row);
			}
			gridMain.EndUpdate();
		}

		private bool ChangePlansWarningsOk(long newFeeSchedNum,List<InsPlanRow> listInsPlanRowsToChange) {
			if(gridMain.ListGridRows.Count==0) {
				MsgBox.Show(this,"No rows to fix.");
				return false;
			}
			bool isBlueBookOn=PrefC.GetEnum<AllowedFeeSchedsAutomate>(PrefName.AllowedFeeSchedsAutomate)==AllowedFeeSchedsAutomate.BlueBook;
			FeeScheduleType feeScheduleTypeSelected=(FeeScheduleType)listType.SelectedIndex;
			//Prevent Manual Blue Book fee schedules from changing while BlueBook is turned off.
			if(!isBlueBookOn && feeScheduleTypeSelected==FeeScheduleType.ManualBlueBook) {
				MessageBox.Show(Lan.g(this,"Cannot change Manual Blue Book fee schedules while the Blue Book feature is turned off."));
				return false;
			}
			if(listInsPlanRowsToChange.Count==0) {
				MsgBox.Show(this,"The selected plans already have this fee schedule.");
				return false;
			}
			if(MessageBox.Show(this,GetFeeSchedQuestion(listInsPlanRowsToChange.Count,comboFeeSchedNew.GetStringSelectedItems(),newFeeSchedNum==0),"",
				MessageBoxButtons.OKCancel)!=DialogResult.OK)
			{
				return false;
			}
			long countPlansToDisable=GetCountPlansToDisableBlueBook(newFeeSchedNum,listInsPlanRowsToChange);
			_disableBlueBook=false;
			if(countPlansToDisable>0) {
				//If Blue Book is off, we don't want to prompt the user, but we still want to disable blue book for the plans.
				if(!isBlueBookOn || MsgBox.Show(MsgBoxButtons.YesNo,countPlansToDisable+" "+
					Lan.g(this,"plan(s) currently have Blue Book enabled. Do you want to disable Blue Book for these plans and delete the associated Blue Book data?")))
				{
					_disableBlueBook=true;
				}
			}
			long countPlansToEnable=GetCountPlansToEnableBlueBook(newFeeSchedNum,listInsPlanRowsToChange);
			_enableBlueBook=false;
			if(countPlansToEnable>0) {
				//If Blue Book is off, we don't want to prompt the user, but we still want to enable blue book for the plans.
				if(!isBlueBookOn || MsgBox.Show(this, MsgBoxButtons.YesNo,countPlansToEnable+" "+
					Lan.g(this,"plan(s) currently do not have Blue Book enabled that are eligible for Blue Book. Do you want to enable Blue Book for these plans?")))
				{
					_enableBlueBook=true;
				}
			}
			//passed all user warnings, ok to proceed with changing
			return true;
		}

		///<summary>RULES-B, B9 (docs/specs/inventory-answers.md): what Change will do, in place of a password that was the same in every copy of the
		///program. The permission protects the plans.</summary>
		public static string GetFeeSchedQuestion(int countPlans,string feeSched,bool isNone) {
			string text=Lan.g("FormFeesForIns","Insurance plans that will change")+": "+countPlans+"\r\n";
			if(isNone) {
				return text+Lan.g("FormFeesForIns","They will have no fee schedule of this type. Continue?");
			}
			return text+Lan.g("FormFeesForIns","Their new fee schedule")+": "+feeSched+"\r\n"+Lan.g("FormFeesForIns","Continue?");
		}

		///<summary>RULES-B, B9: as GetFeeSchedQuestion, for the plan type.</summary>
		public static string GetPlanTypeQuestion(int countPlans,string planType) {
			return Lan.g("FormFeesForIns","Insurance plans that will change")+": "+countPlans+"\r\n"
				+Lan.g("FormFeesForIns","Their new plan type")+": "+planType+"\r\n"
				+Lan.g("FormFeesForIns","Continue?");
		}

		private long GetCountPlansToDisableBlueBook(long newFeeSchedNum,List<InsPlanRow> listInsPlanRowsToChange) {
			if(newFeeSchedNum>0) {
				return listInsPlanRowsToChange.FindAll(x => x.PlanType=="" && x.IsBlueBookEnabled && x.FeeSched==0).Count;
			}
			return 0;
		}

		private long GetCountPlansToEnableBlueBook(long newFeeSchedNum,List<InsPlanRow> listInsPlanRowsToChange) {
			if(newFeeSchedNum==0) {
				return listInsPlanRowsToChange.FindAll(plan => plan.PlanType=="" && !plan.IsBlueBookEnabled && plan.FeeSched!=0).Count;
			}
			return 0;
		}

		private void comboFeeSchedWithout_SelectionChangeCommitted(object sender,EventArgs e) {
			FillGrid();
		}

		private void comboFeeSchedWith_SelectionChangeCommitted(object sender,EventArgs e) {
			FillGrid();
		}

		private void comboInsPlanTypeWith_SelectionChangeCommitted(object sender,EventArgs e) {
			FillGrid();
		}

		private void butSelectAll_Click(object sender,EventArgs e) {
			if(SayIfLoading()) {
				return;
			}
			gridMain.SetAll(true);
		}

		private void butPrint_Click(object sender,EventArgs e) {
			if(SayIfLoading()) {
				return;
			}
			_pagesPrinted=0;
			_hasHeadingPrinted=false;
			PrinterL.TryPrintOrDebugRpPreview(pd_PrintPage,PrintedItem.Of(PrintedKind.InsPlanFees));
		}

		private void pd_PrintPage(object sender,System.Drawing.Printing.PrintPageEventArgs e) {
			Rectangle rectangleBounds=e.MarginBounds;
			//new Rectangle(50,40,800,1035);//Some printers can handle up to 1042
			Graphics g=e.Graphics;
			string text;
			Font fontHeading=new Font("Arial",13,FontStyle.Bold);
			Font fontSubHeading=new Font("Arial",10,FontStyle.Bold);
			int yPos=rectangleBounds.Top;
			int center=rectangleBounds.X+rectangleBounds.Width/2;
			#region printHeading
			if(!_hasHeadingPrinted) {
				text=Lan.g(this,"Check Insurance Plan Fees");
				g.DrawString(text,fontHeading,Brushes.Black,center-g.MeasureString(text,fontHeading).Width/2,yPos);
				//Add a header for each search term used
				text="Fee Schedule Type: "+listType.SelectedItem.ToString();
				yPos+=(int)g.MeasureString(text,fontHeading).Height;
				g.DrawString(text,fontSubHeading,Brushes.Black,center-g.MeasureString(text,fontSubHeading).Width/2,yPos);
				if(!string.IsNullOrEmpty(textCarrier.Text)) {
					text="Carrier Like: "+textCarrier.Text;
					yPos+=(int)g.MeasureString(text,fontHeading).Height;
					g.DrawString(text,fontSubHeading,Brushes.Black,center-g.MeasureString(text,fontSubHeading).Width/2,yPos);
				}
				if(!string.IsNullOrEmpty(textCarrierNot.Text)) {
					text="Carrier Not Like: "+textCarrierNot.Text;
					yPos+=(int)g.MeasureString(text,fontHeading).Height;
					g.DrawString(text,fontSubHeading,Brushes.Black,center-g.MeasureString(text,fontSubHeading).Width/2,yPos);
				}
				if(comboFeeSchedWith.SelectedIndex!=0) {
					text="With Fee Schedule: "+comboFeeSchedWith.SelectedItem.ToString();
					yPos+=(int)g.MeasureString(text,fontHeading).Height;
					g.DrawString(text,fontSubHeading,Brushes.Black,center-g.MeasureString(text,fontSubHeading).Width/2,yPos);
				}
				if(comboFeeSchedWithout.SelectedIndex!=0) {
					text="Without Fee Schedule: "+comboFeeSchedWithout.SelectedItem.ToString();
					yPos+=(int)g.MeasureString(text,fontHeading).Height;
					g.DrawString(text,fontSubHeading,Brushes.Black,center-g.MeasureString(text,fontSubHeading).Width/2,yPos);
				}
				yPos+=20;
				_hasHeadingPrinted=true;
				_headingPrintH=yPos;
			}
			#endregion
			yPos=gridMain.PrintPage(g,_pagesPrinted,rectangleBounds,_headingPrintH);
			_pagesPrinted++;
			if(yPos==-1) {
				e.HasMorePages=true;
			}
			else {
				e.HasMorePages=false;
			}
			g.Dispose();
		}

		private void butChangeInsPlanType_Click(object sender,EventArgs e) {
			if(SayIfLoading()) {
				return;
			}
			if(gridMain.SelectedGridRows.Count==0) {
				MsgBox.Show(this,"No rows selected to change.");
				return;
			}
			if(comboInsPlanType.SelectedIndex==0) {
				MsgBox.Show(this,"Must choose a new Insurance Plan Type.");
				return;
			}
			if(!Security.IsAuthorized(EnumPermType.InsPlanEdit)) {
				return;
			}
			using IDisposable saves=_apiList?.Saves();
			string newInsPlanType = comboInsPlanType.GetSelected<string>();
			bool enableBlueBook=newInsPlanType=="" //new plan type is Cat%
					&& PrefC.GetEnum<AllowedFeeSchedsAutomate>(PrefName.AllowedFeeSchedsAutomate)==AllowedFeeSchedsAutomate.BlueBook;
			List<InsPlanRow> listInsPlanRowsToChange=gridMain.SelectedTags<InsPlanRow>().FindAll(x=>x.PlanType!=newInsPlanType);
			if(listInsPlanRowsToChange.Count==0) {
				MsgBox.Show(this,"The selected plans already have this plan type.");
				return;
			}
			if(MessageBox.Show(this,GetPlanTypeQuestion(listInsPlanRowsToChange.Count,comboInsPlanType.GetStringSelectedItems()),"",
				MessageBoxButtons.OKCancel)!=DialogResult.OK)
			{
				return;
			}
			Cursor=Cursors.WaitCursor;
			//If any plans are switching from percentage to flat copay, medicaid, or capitation, the % benefits to that plan are going
			//to be removed. Require user to acknowledge this.
			if(listInsPlanRowsToChange.Any(x=>x.PlanType.In("","p")) && newInsPlanType.In("f","c")) {
				if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,"Plans changing from cat% or ppo% to flat copay, medicaid, or capitation will lose all percentage benefits. Continue?")) {
					Cursor=Cursors.Default;
					return;
				}
				//User has consented to the potential removal of percent benefits in those plans.
				for(int i=0;!InsuranceCalls.IsOn() && i<listInsPlanRowsToChange.Count;i++) {//MA-ROUTE-INS: through the API the change of the type removes them
					if(listInsPlanRowsToChange[i].PlanType.In("f","c")) {
						continue;
					}
					List<Benefit> listBenefits=Benefits.GetForPlanOrPatPlan(listInsPlanRowsToChange[i].PlanNum,0);
					listBenefits.Where(x=>x.Percent>0).ForEach(x=>Benefits.Delete(x));
				}
			}
			List<long> listInsPlanNumsToChange=listInsPlanRowsToChange.Select(x=>x.PlanNum).ToList();
			try {
				InsPlans.ChangeInsPlanTypes(listInsPlanNumsToChange,newInsPlanType,enableBlueBook);
			}
			catch(ClaimsAreaFailedException ex) {//MA-ROUTE-INS: refused by the API, nothing was changed
				Cursor=Cursors.Default;
				InsuranceL.ShowRefusal(ex);
				return;
			}
			gridMain.SetAll(false);
			FillGrid();
			comboInsPlanType.SelectedIndex=0;
			Cursor=Cursors.Default;
			MessageBox.Show(Lan.g(this,"Plans changed: ")+listInsPlanNumsToChange.Count.ToString());
		}

		private void butChangeFeeSchedule_Click(object sender,System.EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.InsPlanEdit)) {
				return;
			}
			if(SayIfLoading()) {
				return;
			}
			if(gridMain.SelectedIndices.Length==0) {
				gridMain.SetAll(true);
			}
			using IDisposable saves=_apiList?.Saves();
			long newFeeSchedNum=0;
			if(comboFeeSchedNew.SelectedIndex!=0) {
				newFeeSchedNum=_listFeeSchedsForType[comboFeeSchedNew.SelectedIndex-1].FeeSchedNum;
			}
			List<InsPlanRow> listInsPlanRowsToChange=gridMain.SelectedTags<InsPlanRow>().FindAll(x => x.FeeSched!=newFeeSchedNum);
			if(listType.GetSelected<string>().Equals("FixedBenefit")) {
				bool doNotChange=listInsPlanRowsToChange.Any(x => x.PlanType!="p" || !_listFixedBenefitFeeSchedNums.Contains(x.FeeSched));
				if(doNotChange) {
					MsgBox.Show(this, "Cannot change FixedBenefit fee schedules for plans that aren't Fixed Benefit PPO Plans.");
					return;
				}
			}
			if(listType.GetSelected<string>().Equals("CoPay")) {
				bool doNotChange=listInsPlanRowsToChange.Any(x => x.PlanType=="p" && _listFixedBenefitFeeSchedNums.Contains(x.FeeSched));
				if(doNotChange) {
					MsgBox.Show(this, "Cannot assign CoPay fee schedules to Fixed Benefit PPO plans.");
					return;
				}
			}
			if(!ChangePlansWarningsOk(newFeeSchedNum,listInsPlanRowsToChange)) {
				return;
			}
			Cursor=Cursors.WaitCursor;
			List<long> listInsPlanNumsToChange=listInsPlanRowsToChange.Select(x => x.PlanNum).ToList();
			long rowsChanged;
			try {
				rowsChanged=InsPlans.ChangeFeeScheds(listInsPlanNumsToChange,newFeeSchedNum,(FeeScheduleType)listType.SelectedIndex,_disableBlueBook,_enableBlueBook);
			}
			catch(ClaimsAreaFailedException ex) {//MA-ROUTE-INS: refused by the API, nothing was changed
				Cursor=Cursors.Default;
				InsuranceL.ShowRefusal(ex);
				return;
			}
			gridMain.SetAll(false);
			FillGrid();
			Cursor=Cursors.Default;
			MessageBox.Show(Lan.g(this,"Plans changed: ")+rowsChanged.ToString());
		}

		///<summary>Holds InsPlan data needed in this form.</summary>
		private class InsPlanRow {
			public long PlanNum;
			public bool IsBlueBookEnabled;
			public string PlanType;
			public long FeeSched;

			///<summary>Creates an InsPlanRow from a DataRow.</summary>
			public InsPlanRow(DataRow dataRow) {
				PlanNum=PIn.Long(dataRow["PlanNum"].ToString());
				IsBlueBookEnabled=PIn.Bool(dataRow["IsBlueBookEnabled"].ToString());
				PlanType=PIn.String(dataRow["PlanType"].ToString());
				FeeSched=PIn.Long(dataRow["FeeSched"].ToString());
			}
		}

	}
}