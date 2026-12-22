// SCRIBE-6 (docs/specs/scribe-orders-documents-visits.md, section 1; docs/port-notes/SCRIBE-6.md): what was dictated of a patient's medical history, in Medical: the words beside the
// list they are about. The program never enters an allergy, a medication or a problem: staff read the words and enter, change or end it with this window's own buttons.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Speech;
using OpenPmsDentalBusiness.Speech.Charting;

namespace OpenPmsDental {
	public partial class FormMedical {
		private const int WIDTH_DICTATED=240;
		private UI.Button? butDictate;
		private DictationDraftBox? _dictationDraftBox;
		///<summary>One for each list, made with the window and shown once there is something to show.</summary>
		private readonly List<DictatedPane> _listDictatedPanes=new List<DictatedPane>();
		///<summary>What was dictated and could not be drafted, as it was said: on each of the lists.</summary>
		private readonly List<string> _listTextsDictated=new List<string>();
		///<summary>The main window's; the galleries and tests of this window alone give their own.</summary>
		public Func<DictationHost?> FuncDictationHost=DictationHost.Find;

		///<summary>What was said of this patient's medical history, to show beside the lists.</summary>
		public List<OrderItem> ListOrdersDictated { get; set; }=new List<OrderItem>();

		private sealed class DictatedPane {
			public string TabName="";
			public OrderKind Kind;
			public GridOD Grid=null!;
			public GridOD GridMain=null!;
			public bool IsShown;
		}

		///<summary>The tab of a flag's list.</summary>
		public static string GetTabName(OrderKind orderKind) {
			switch(orderKind) {
				case OrderKind.Allergy: return nameof(tabAllergies);
				case OrderKind.Medication: return nameof(tabMedications);
				default: return nameof(tabProblems);
			}
		}

		///<summary>Before the layout manager takes the controls.</summary>
		private void BuildDictated() {
			butDictate=new UI.Button { Name="butDictate",Text=DictationNoteBox.TextDictate,Bounds=new Rectangle(8,484,84,25),Anchor=AnchorStyles.Bottom|AnchorStyles.Left,TabIndex=60,
				Visible=false };
			Controls.Add(butDictate);
			FormClosing+=(sender,e) => e.Cancel|=DialogResult!=DialogResult.OK && !CanLeaveDictation();
			foreach((OrderKind orderKind,GridOD gridMain) in new[] { (OrderKind.Allergy,gridAllergies),(OrderKind.Medication,gridMeds),(OrderKind.Problem,gridDiseases) }) {
				GridOD gridDictated=new GridOD { Name="gridDictated"+orderKind,Title="Dictated: enter what belongs here",TranslationName="TableMedicalDictated",HasMultilineHeaders=false,
					Bounds=new Rectangle(gridMain.Right-WIDTH_DICTATED,gridMain.Top,WIDTH_DICTATED,gridMain.Height),Anchor=AnchorStyles.Top|AnchorStyles.Bottom|AnchorStyles.Right,
					SelectionMode=GridSelectionMode.None,WrapText=true,Visible=false };
				gridMain.Parent!.Controls.Add(gridDictated);
				_listDictatedPanes.Add(new DictatedPane { TabName=GetTabName(orderKind),Kind=orderKind,Grid=gridDictated,GridMain=gridMain });
			}
		}

		///<summary>Last in the load, once the lists and their tabs are there.</summary>
		private void LoadDictated() {
			_dictationDraftBox=new DictationDraftBox(this,butDictate!,new DictationTarget(DictationPlaceKind.MedHistory,_patient.PatNum,0),FuncDictationHost(),
				"Speak the allergies, medications and problems; the words are shown beside the lists, and you enter them",TakeDictated,InsertDictated);
			ShowDictated();
		}

		private void TakeDictated(DictationListResult dictationListResult) {
			int id=ListOrdersDictated.Count;
			List<OrderItem> listOrderItems=DictatedOrders.Create(dictationListResult,CultureInfo.CurrentCulture,ref id);
			ListOrdersDictated.AddRange(listOrderItems);
			_listTextsDictated.AddRange(dictationListResult.Orders!.Questions);
			ShowDictated();
			if(listOrderItems.Count>0) {
				tabControlFormMedical.SelectTab(GetTabName(listOrderItems[0].Draft.Kind));
			}
		}

		private void InsertDictated(string text) {
			_listTextsDictated.Add(text);
			ShowDictated();
			if(!_listDictatedPanes.Exists(x => x.TabName==tabControlFormMedical.SelectedTab?.Name)) {
				tabControlFormMedical.SelectTab(nameof(tabAllergies));
			}
		}

		private void ShowDictated() {
			foreach(DictatedPane dictatedPane in _listDictatedPanes) {
				List<OrderItem> listOrderItems=ListOrdersDictated.FindAll(x => x.Draft.Kind==dictatedPane.Kind || x.Draft.Kind==OrderKind.Unknown);
				if(listOrderItems.Count==0 && _listTextsDictated.Count==0) {
					continue;
				}
				if(!dictatedPane.IsShown) {//beside the list, which gives it the room
					dictatedPane.IsShown=true;
					Rectangle rectangle=dictatedPane.GridMain.Bounds;
					int width=LayoutManager.Scale(WIDTH_DICTATED);
					//The tab is free to the right of the list, so the list gives up less than what stands beside it takes.
					int right=Math.Max(rectangle.Right,dictatedPane.GridMain.Parent!.ClientSize.Width-LayoutManager.Scale(8));
					LayoutManager.Move(dictatedPane.GridMain,new Rectangle(rectangle.Left,rectangle.Top,right-width-LayoutManager.Scale(8)-rectangle.Left,rectangle.Height));
					LayoutManager.Move(dictatedPane.Grid,new Rectangle(right-width,rectangle.Top,width,rectangle.Height));
					dictatedPane.Grid.Visible=true;
				}
				FillDictated(dictatedPane.Grid,listOrderItems);
			}
		}

		private void FillDictated(GridOD gridDictated,List<OrderItem> listOrderItems) {
			gridDictated.BeginUpdate();
			gridDictated.Columns.Clear();
			gridDictated.Columns.Add(new GridColumn(Lan.g("TableMedicalDictated","Said"),100) { IsWidthDynamic=true });
			gridDictated.NoteSpanStart=0;
			gridDictated.NoteSpanStop=0;
			gridDictated.ListGridRows.Clear();
			foreach(OrderItem orderItem in listOrderItems) {
				GridRow row=new GridRow { Tag=orderItem };
				row.Cells.Add(new GridCell(orderItem.Draft.Text) { Bold=YN.Yes });
				List<string> listMarks=DictatedOrders.GetMarkTexts(orderItem);
				string words=orderItem.Draft.WordsQuoted=="" ? "" : "\""+orderItem.Draft.WordsQuoted+"\"";
				row.Note=string.Join("\r\n",listMarks.Prepend(words).Where(x => x!=""));
				if(listMarks.Count>0) {
					row.ColorBackG=UiTheme.GetColor(EnumUiColor.WarningSubtle);
				}
				gridDictated.ListGridRows.Add(row);
			}
			foreach(string text in _listTextsDictated) {
				gridDictated.ListGridRows.Add(new GridRow(text));
			}
			gridDictated.EndUpdate();
		}

		///<summary>First in Save and in closing: false while a dictation for this window is recorded.</summary>
		private bool CanLeaveDictation() {
			return _dictationDraftBox==null || _dictationDraftBox.CanClose();
		}
	}
}
