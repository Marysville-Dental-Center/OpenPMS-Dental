using System;
using System.Drawing;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Windows.Forms;
using OpenPmsDental.UI;
using OpenPmsDental.ReportingComplex;
using OpenPmsDentalBusiness;

namespace OpenPmsDental{
	/// <summary>
	/// This form is Deprecated.
	/// </summary>
	public partial class FormFormPatEdit : FormODBase {
		//private Question[] QuestionList;
		//private ContrMultInput multInput;
		public FormPat FormPatCur;
		//public bool IsNew;

		///<summary></summary>
		public FormFormPatEdit()
		{
			//
			// Required for Windows Form Designer support
			//
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
			//PatNum=patNum;
			//FormPatCur=formPatCur.Clone();
			//multInput.IsQuestionnaire=true;
		}
		
		///<summary>The questionnaire to open. False, having said why, when it was deleted meanwhile or when there is no answer.</summary>
		public static bool TryRead(long formPatNum,out FormPat formPat) {
			FormPat formPatRead=null;
			bool isRead=FormOpenL.TryReadStored(() => formPatRead=FormPats.GetOne(formPatNum));
			formPat=formPatRead;
			if(isRead && formPat==null) {
				MsgBox.Show("FormFormPatEdit","This questionnaire has been deleted.");
			}
			return formPat!=null;
		}

		private void FormFormPatEdit_Load(object sender,EventArgs e) {
			/*if(IsNew){
				gridMain.Visible=false;
				butDelete.Visible=false;
				//only gets filled once on startup, and not saved until OK.
				for(int i=0;i<QuestionDefList.Length;i++) {
					if(QuestionDefList[i].QuestType==QuestionType.FreeformText) {
						multInput.AddInputItem(QuestionDefList[i].Description,FieldValueType.String,"");
					}
					else if(QuestionDefList[i].QuestType==QuestionType.YesNoUnknown) {
						multInput.AddInputItem(QuestionDefList[i].Description,FieldValueType.YesNoUnknown,YN.Unknown);
					}
				}
			}
			else {*/
			butOK.Visible=false;
			//multInput.Visible=false;
			//Gets filled repeatedly.  Saved each time user double clicks on a row.  Only the answer can be edited.
			FillGrid();
			//}
			/*QuestionDefList=QuestionDefs.Refresh();
			QuestionList=Questions.Refresh(PatNum);
			if(QuestionList.Length==0){
				IsNew=true;
				gridMain.Visible=false;
				butDelete.Visible=false;
				//only gets filled once on startup, and not saved until OK.
				for(int i=0;i<QuestionDefList.Length;i++){
					if(QuestionDefList[i].QuestType==QuestionType.FreeformText){
						multInput.AddInputItem(QuestionDefList[i].Description,FieldValueType.String,"");
					}
					else if(QuestionDefList[i].QuestType==QuestionType.YesNoUnknown) {
						multInput.AddInputItem(QuestionDefList[i].Description,FieldValueType.YesNoUnknown,YN.Unknown);
					}
				}
			}
			else{
				IsNew=false;
				butOK.Visible=false;
				butCancel.Text=Lan.g(this,"Close");
				multInput.Visible=false;
				//Gets filled repeatedly.  Saved each time user double clicks on a row.  Only the answer can be edited.
				FillGrid();
			}*/
		}

		private void FormFormPatEdit_Shown(object sender,EventArgs e) {
			//if(IsNew){
			//	if(QuestionDefList.Length==0){
			//		MsgBox.Show(this,"Go to Setup | Forms and Notes | Questionnaire to setup questions for all patients.");
			//	}
			//}
		}

		private void FillGrid(){
			//QuestionList=Questions.Refresh(PatNum);
			gridMain.BeginUpdate();
			gridMain.Columns.Clear();
			GridColumn col=new GridColumn(Lan.g("TableQuestions","Question"),370);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g("TableQuestions","Answer"),370);
			gridMain.Columns.Add(col);
			gridMain.ListGridRows.Clear();
			GridRow row;
			for(int i=0;i<FormPatCur.QuestionList.Count;i++){
				row=new GridRow();
				row.Cells.Add(FormPatCur.QuestionList[i].Description);
				row.Cells.Add(FormPatCur.QuestionList[i].Answer);
				gridMain.ListGridRows.Add(row);
			}
			gridMain.EndUpdate();
		}

		private void gridMain_CellDoubleClick(object sender,ODGridClickEventArgs e) {
			//only visible if editing existing quesionnaire.
			InputBoxParam inputBoxParam=new InputBoxParam();
			inputBoxParam.InputBoxType_=InputBoxType.TextBox;
			inputBoxParam.LabelText=FormPatCur.QuestionList[e.Row].Description;
			inputBoxParam.Text=FormPatCur.QuestionList[e.Row].Answer;
			InputBox inputBox=new InputBox(inputBoxParam);
			inputBox.ShowDialog();
			if(inputBox.IsDialogOK && !TextLimits.IsTooLong<Question>(inputBox.StringResult,nameof(Question.Answer),Lan.g(this,"Answer"))){
				Question questionOld=SetupListsL.Copy(FormPatCur.QuestionList[e.Row]);
				FormPatCur.QuestionList[e.Row].Answer=inputBox.StringResult;
				SetupListsL.TrySave(() => ChangedElsewhereL.Save(this,() => Questions.Update(FormPatCur.QuestionList[e.Row],questionOld),entered:inputBox.StringResult),FormPatCur.QuestionList[e.Row],questionOld);
			}
			FillGrid();
		}

		private void butDelete_Click(object sender,EventArgs e) {
			//only visible if editing existing quesionnaire.
			if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,"Delete this questionnaire?")){
				return;
			}
			if(!SetupListsL.TrySave(() => FormPats.Delete(FormPatCur.FormPatNum))) {
				return;
			}
			DialogResult=DialogResult.OK;
		}

		private void butOK_Click(object sender, System.EventArgs e) {
			//only visible if IsNew
			/*
			FormPats.Insert(FormPatCur);
			Question quest;
			ArrayList ALval;
			for(int i=0;i<QuestionDefList.Length;i++){
				quest=new Question();
				quest.PatNum=FormPatCur.PatNum;
				quest.ItemOrder=QuestionDefList[i].ItemOrder;
				quest.Description=QuestionDefList[i].Description;
				if(QuestionDefList[i].QuestType==QuestionType.FreeformText){
					ALval=multInput.GetCurrentValues(i);
					if(ALval.Count>0){
						quest.Answer=ALval[0].ToString();
					}
					//else it will just be blank
				}
				else if(QuestionDefList[i].QuestType==QuestionType.YesNoUnknown){
					quest.Answer=Lan.g("enumYN",multInput.GetCurrentValues(i)[0].ToString());
				}
				quest.FormPatNum=FormPatCur.FormPatNum;
				Questions.Insert(quest);
			}*/
			DialogResult=DialogResult.OK;
		}

	}
}