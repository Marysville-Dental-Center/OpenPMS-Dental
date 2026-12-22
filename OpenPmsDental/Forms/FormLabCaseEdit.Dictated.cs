// SCRIBE-6 (docs/specs/scribe-orders-documents-visits.md, section 1; docs/port-notes/SCRIBE-6.md): a dictated lab case in Edit Lab Case: Dictate beside the instructions, and the
// window filled in from the line of the Chart's Dictation tab. The instructions, the due date when one could be counted, and the laboratory when there is only one; what to check
// is said under them. It is in the window's fields only, until its own Save.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Speech;
using OpenPmsDentalBusiness.Speech.Charting;

namespace OpenPmsDental {
	public partial class FormLabCaseEdit {
		private UI.Button? butDictate;
		private Label? labelDictated;
		private DictationDraftBox? _dictationDraftBox;
		private OrderItem? _orderItemDictated;
		private long _aptNumDictated;
		///<summary>What was filled in from a dictation is a change that is not saved, though it was there when the window opened.</summary>
		private bool _isDictated;
		///<summary>The main window's; the galleries and tests of this window alone give their own.</summary>
		public Func<DictationHost?> FuncDictationHost=DictationHost.Find;

		///<summary>Before the layout manager takes the controls.</summary>
		private void BuildDictated() {
			butDictate=new UI.Button { Name="butDictate",Text=DictationNoteBox.TextDictate,Bounds=new Rectangle(8,342,84,24),TabIndex=5,Visible=false };
			Controls.Add(butDictate);
			labelDictated=new Label { Name="labelDictated",Bounds=new Rectangle(98,444,330,42),TextAlign=ContentAlignment.TopLeft,ForeColor=UiTheme.GetColor(EnumUiColor.Danger),
				Anchor=AnchorStyles.Bottom|AnchorStyles.Left,Visible=false };
			Controls.Add(labelDictated);
		}

		///<summary>Before the window is shown: what it opens with. aptNum: the visit's appointment, 0 for none.</summary>
		public void FillDictated(OrderItem orderItem,long aptNum) {
			_orderItemDictated=orderItem;
			_aptNumDictated=aptNum;
		}

		///<summary>First in the load: into the lab case the fields are filled from, which is not saved by this.</summary>
		private void LoadDictated() {
			if(_orderItemDictated!=null) {
				_isDictated=true;
				LabCaseCur.AptNum=_aptNumDictated;
				LabCaseCur.Instructions=_orderItemDictated.GetNote();
				LabCaseCur.DateTimeDue=_orderItemDictated.DateDue??DateTime.MinValue;
				List<Laboratory> listLaboratories=Laboratories.Refresh().FindAll(x => !x.IsHidden);
				if(listLaboratories.Count==1) {
					LabCaseCur.LaboratoryNum=listLaboratories[0].LaboratoryNum;
				}
				ShowDictatedMarks(_orderItemDictated);
			}
			if(LabCaseCur.PatNum!=0) {
				_dictationDraftBox=new DictationDraftBox(this,butDictate!,new DictationTarget(DictationPlaceKind.LabCase,LabCaseCur.PatNum,0),FuncDictationHost(),
					"Speak the restoration, the teeth, the material, the shade and when it is due",TakeDictated,InsertDictated);
			}
		}

		///<summary>Dictated in this window: after the instructions that are there, and the due date when there is none. When there is another, the dictated one is written in the instructions,
		///and that is said: one of the two is wrong.</summary>
		private void TakeDictated(DictationListResult dictationListResult) {
			int id=0;
			OrderItem? orderItem=DictatedOrders.Create(dictationListResult,CultureInfo.CurrentCulture,ref id).FirstOrDefault();
			if(orderItem==null) {
				return;
			}
			_isDictated=true;
			string dateDueTyped=textDateDue.Text.Trim();
			bool isOtherDue=orderItem.DateDue!=null && dateDueTyped!="" && !(DateTime.TryParse(dateDueTyped,out DateTime dateTimeTyped) && dateTimeTyped.Date==orderItem.DateDue.Value.Date);
			InsertDictated(isOtherDue ? orderItem.GetNoteWithDue() : orderItem.GetNote());
			if(orderItem.DateDue!=null && dateDueTyped=="") {
				textDateDue.Text=orderItem.DateDue.Value.ToShortDateString()+" "+orderItem.DateDue.Value.ToShortTimeString();
			}
			ShowDictatedMarks(orderItem,isOtherDue ? Lan.g(this,"Another due date was dictated: it is in the instructions.") : "");
		}

		private void InsertDictated(string text) {
			_isDictated=true;
			textInstructions.Text=textInstructions.Text.TrimEnd()+(textInstructions.Text.Trim()=="" ? "" : "\r\n")+text;
			textInstructions.Select(textInstructions.Text.Length,0);
		}

		private void ShowDictatedMarks(OrderItem orderItem,string markOfWindow="") {
			string marks=(markOfWindow+" "+DictatedOrders.GetMarksInOne(orderItem)).Trim();
			labelDictated!.Text=marks=="" ? "" : Lan.g(this,"Dictated.")+" "+marks;
			labelDictated.Visible=marks!="";
		}

		///<summary>False while a dictation for this window is recorded.</summary>
		private bool CanLeaveDictation() {
			return _dictationDraftBox==null || _dictationDraftBox.CanClose();
		}
	}
}
