// SCRIBE-2b (docs/specs/scribe-structured-entry.md, section 4): the practice's code for one kind of work, for the cases chosen here: how many surfaces, which teeth, upper or
// lower, primary or permanent, as far as its code depends on them. OK gives the choice back to Setup > Chart > Dictation, Words; nothing is saved here.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Input;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Speech.Charting;
using OpenPmsDentalBusiness.Speech.Readers;
using WpfControls.UI;

namespace OpenPmsDental {
	public partial class FrmDictationWordEdit:FrmODBase {
		private readonly WorkCodeTable _workCodeTable;
		private readonly WorkCodeRow _workCodeRow;
		private readonly Func<long>? _funcPickProcedureCode;
		///<summary>The conditions this kind of work's code depends on, each with its list; at most three.</summary>
		private readonly List<Condition> _listConditions=new List<Condition>();

		private sealed class Condition {
			public WorkCodeFacts Fact;
			public ComboBox Combo=null!;
			///<summary>What OK says while nothing is chosen.</summary>
			public string Ask="";
		}

		///<summary>The code and its cases, on OK.</summary>
		public WorkCodeChoice Choice { get; private set; }

		public FrmDictationWordEdit(WorkCodeTable workCodeTable,WorkCodeRow workCodeRow,Func<long>? funcPickProcedureCode) {
			_workCodeTable=workCodeTable;
			_workCodeRow=workCodeRow;
			_funcPickProcedureCode=funcPickProcedureCode;
			Choice=workCodeRow.Choice;
			InitializeComponent();
			Load+=FrmDictationWordEdit_Load;
			PreviewKeyDown+=FrmDictationWordEdit_PreviewKeyDown;
		}

		private void FrmDictationWordEdit_Load(object? sender,EventArgs e) {
			Lang.F(this);
			labelSpoken.ColorText=UiTheme.GetColorWpf(EnumUiColor.TextSecondary);
			labelDescription.ColorText=UiTheme.GetColorWpf(EnumUiColor.TextSecondary);
			WorkWord workWord=_workCodeRow.Word;
			labelKindValue.Text=workWord.Name;
			labelSpoken.Text="Said as: "+string.Join(", ",workWord.Spoken.Take(6));
			WorkCodeChoice choice=_workCodeRow.Choice;
			bool isNew=choice.ProcCode=="";
			if((workWord.CodeFacts&WorkCodeFacts.SurfaceCount)!=0) {
				//Without a code yet, the number of surfaces is asked: one code for any number is right for some practices, but never by accident.
				AddCondition(WorkCodeFacts.SurfaceCount,"Surfaces","Choose for how many surfaces this code is.",
					new[] { ("Any number",(object)0),("1",1),("2",2),("3",3),("4",4),("5",5) },isNew && choice.SurfaceCount==0 ? null : (object)choice.SurfaceCount);
			}
			if((workWord.CodeFacts&(WorkCodeFacts.Position|WorkCodeFacts.ToothType))!=0) {
				List<(string,object)> listItems=new List<(string,object)> { ("All teeth",WorkPosition.Any) };
				listItems.AddRange(WorkCodeTable.GetPositions(workWord).Select(x => (x.ToString(),(object)x)));
				AddCondition(WorkCodeFacts.Position,"Teeth","Choose which teeth this code is for.",listItems,choice.Position);
			}
			if((workWord.CodeFacts&WorkCodeFacts.Arch)!=0) {
				AddCondition(WorkCodeFacts.Arch,"Arch","Choose the arch.",new[] { ("Upper and lower",(object)""),("Upper","U"),("Lower","L") },choice.Arch);
			}
			if((workWord.CodeFacts&WorkCodeFacts.Dentition)!=0) {
				AddCondition(WorkCodeFacts.Dentition,"Dentition","Choose primary or permanent teeth.",
					new[] { ("Primary and permanent",(object)WorkDentition.Any),("Primary",WorkDentition.Primary),("Permanent",WorkDentition.Permanent) },choice.Dentition);
			}
			Label[] arrayLabels={ labelFirst,labelSecond,labelThird };
			ComboBox[] arrayCombos={ comboFirst,comboSecond,comboThird };
			for(int i=_listConditions.Count;i<arrayCombos.Length;i++) {
				arrayLabels[i].Visible=false;
				arrayCombos[i].Visible=false;
			}
			//The code stands under the last condition.
			double up=(arrayCombos.Length-_listConditions.Count)*(comboSecond.Margin.Top-comboFirst.Margin.Top);
			foreach(System.Windows.FrameworkElement frameworkElement in new System.Windows.FrameworkElement[] { labelCode,textCode,butPick,labelDescription }) {
				System.Windows.Thickness thickness=frameworkElement.Margin;
				frameworkElement.Margin=new System.Windows.Thickness(thickness.Left,thickness.Top-up,thickness.Right,thickness.Bottom);
			}
			butPick.IsEnabled=_funcPickProcedureCode!=null;
			ShowCode(choice.ProcCode);
		}

		private void AddCondition(WorkCodeFacts fact,string label,string ask,IEnumerable<(string Text,object Value)> items,object? value) {
			int index=_listConditions.Count;
			Label labelCondition=new[] { labelFirst,labelSecond,labelThird }[index];
			ComboBox comboBox=new[] { comboFirst,comboSecond,comboThird }[index];
			labelCondition.Text=label;
			List<(string Text,object Value)> listItems=items.ToList();
			foreach((string text,object itemValue) in listItems) {
				comboBox.Items.Add(text,itemValue);
			}
			comboBox.SelectedIndex=value==null ? -1 : listItems.FindIndex(x => x.Value.Equals(value));
			_listConditions.Add(new Condition { Fact=fact,Combo=comboBox,Ask=ask });
		}

		private T GetValue<T>(WorkCodeFacts fact,T valueNone) {
			Condition? condition=_listConditions.Find(x => x.Fact==fact);
			return condition!=null && condition.Combo.SelectedItem is T value ? value : valueNone;
		}

		private void ShowCode(string procCode) {
			textCode.Text=procCode;
			labelDescription.Text=_workCodeTable.PracticeCodes.GetCode(procCode)?.Descript??"";
		}

		private void butPick_Click(object? sender,EventArgs e) {
			if(_funcPickProcedureCode==null) {
				return;
			}
			ProcedureCode? procedureCode=_workCodeTable.PracticeCodes.GetCode(_funcPickProcedureCode());
			if(procedureCode!=null) {
				ShowCode(procedureCode.ProcCode);
			}
		}

		private void butOK_Click(object? sender,EventArgs e) {
			Condition? conditionOpen=_listConditions.Find(x => x.Combo.SelectedIndex<0);
			if(conditionOpen!=null) {
				MsgBox.Show(this,conditionOpen.Ask);
				return;
			}
			if(textCode.Text=="") {
				MsgBox.Show(this,"Pick a procedure code.");
				return;
			}
			WorkCodeChoice choice=new WorkCodeChoice(_workCodeRow.Word.Key,textCode.Text,GetValue(WorkCodeFacts.SurfaceCount,0),GetValue(WorkCodeFacts.Position,WorkPosition.Any),
				GetValue(WorkCodeFacts.Arch,""),GetValue(WorkCodeFacts.Dentition,WorkDentition.Any));
			string problem=_workCodeTable.GetCodeProblem(choice);
			if(problem!="") {
				MsgBox.Show(this,problem);
				return;
			}
			Choice=choice;
			IsDialogOK=true;
		}

		private void FrmDictationWordEdit_PreviewKeyDown(object sender,KeyEventArgs e) {
			if(butPick.IsAltKey(Key.P,e)) {
				butPick_Click(this,EventArgs.Empty);
			}
			else if(butOK.IsAltKey(Key.O,e)) {
				butOK_Click(this,EventArgs.Empty);
			}
			else if(butCancel.IsAltKey(Key.C,e)) {
				butCancel_Click(this,EventArgs.Empty);
			}
		}

		private void butCancel_Click(object? sender,EventArgs e) {
			IsDialogOK=false;
		}
	}
}
