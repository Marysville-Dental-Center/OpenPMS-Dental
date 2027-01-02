using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Procs;

namespace OpenPmsDental {
	///<summary>Insurance History: two dates per row (Open Dental 25.1), each with Edit (date picker) and Remove (25.2), also on the right-click menu of
	///the date. From Open Dental 26.1 the rows come from code groups marked Show In History (InsHistCategories), one per group and four for a Perio
	///Four Quadrants group, in code group order; before, there were ten fixed rows whose codes came from preferences. The rules are in InsHistDates.
	///Dates are applied when the user clicks Save.</summary>
	public partial class FormInsHistSetup:FormODBase {
		private long _patNum;
		private InsHistShown _insHistShown;
		private InsSub _insSub;
		///<summary>One row per Insurance History row (InsHistCategories.GetAll), built from the code group cache when the window is created.</summary>
		private List<CategoryRow> _listCategoryRows=new List<CategoryRow>();
		///<summary>Shared by every date box. Its SourceControl says which box was right-clicked.</summary>
		private ContextMenuStrip _contextMenuDate;
		private ToolStripMenuItem _menuItemEdit;
		private ToolStripMenuItem _menuItemRemove;
		///<summary>A row's date box, and its Edit and Remove buttons after it (UiGrid.ITEM_GAP apart).</summary>
		private const int WIDTH_DATE=80;
		private const int WIDTH_EDIT=40;
		private const int WIDTH_REMOVE=56;

		public FormInsHistSetup(long patNum,InsSub insSub) {
			InitializeComponent();
			AddCategoryRows();//Before the layout manager, so the rows are scaled like controls from the designer.
			InitializeLayoutManager();
			Lan.F(this);
			_patNum=patNum;
			_insSub=insSub;
		}

		///<summary>Adds a label, two date boxes and their Edit and Remove buttons for each row, or a note when no code group is marked Show In History,
		///puts Save under the last row and sizes the window to fit. Save is anchored to the top left (the designer's default): with a bottom anchor
		///WinForms would move it again when ClientSize changes here, by the difference between the designer's client height and the new one, which
		///put it on the heading or above the window when there are only a few rows.</summary>
		private void AddCategoryRows() {
			_contextMenuDate=new ContextMenuStrip();
			_menuItemEdit=new ToolStripMenuItem(Lan.g(this,"Edit Date"),null,menuItemEdit_Click);
			_menuItemRemove=new ToolStripMenuItem(Lan.g(this,"Remove Date"),null,menuItemRemove_Click);
			_contextMenuDate.Items.Add(_menuItemEdit);
			_contextMenuDate.Items.Add(_menuItemRemove);
			_contextMenuDate.Opening+=contextMenuDate_Popup;
			Disposed+=(sender,e) => _contextMenuDate.Dispose();
			List<InsHistCategory> listInsHistCategories=InsHistCategories.GetAll();
			//The layout grid (UI-12, CodeBase.UiGrid), in the designer's units: the rows start the caption gap under the Most Recent and Previous
			//captions, one per row pitch; the two date slots stand the item gap apart with the second ending on the right padding (the captions
			//stand over the slots); each row's label runs from the padding to the label gap before the first slot.
			int widthSlot=WIDTH_DATE+UiGrid.ITEM_GAP+WIDTH_EDIT+UiGrid.ITEM_GAP+WIDTH_REMOVE;
			int xSlotFirst=ClientSize.Width-UiGrid.PAD-InsHistDates.DATES_PER_CATEGORY*widthSlot-(InsHistDates.DATES_PER_CATEGORY-1)*UiGrid.ITEM_GAP;
			labelMostRecent.Left=xSlotFirst;
			labelPrevious.Left=xSlotFirst+widthSlot+UiGrid.ITEM_GAP;
			int y=labelMostRecent.Bottom+UiGrid.CAPTION_GAP;
			int tabIndex=10;
			for(int i=0;i<listInsHistCategories.Count;i++) {
				CategoryRow categoryRow=new CategoryRow();
				categoryRow.InsHistCategory=listInsHistCategories[i];
				categoryRow.Label=new Label();
				categoryRow.Label.Location=new Point(UiGrid.PAD,y);
				categoryRow.Label.Size=new Size(xSlotFirst-UiGrid.LABEL_GAP-UiGrid.PAD,UiGrid.FIELD_HEIGHT);
				categoryRow.Label.Text=listInsHistCategories[i].Description;
				categoryRow.Label.TextAlign=ContentAlignment.MiddleRight;
				categoryRow.Label.Name="labelInsHist"+i.ToString();
				Controls.Add(categoryRow.Label);
				for(int slot=0;slot<InsHistDates.DATES_PER_CATEGORY;slot++) {
					int x=xSlotFirst+slot*(widthSlot+UiGrid.ITEM_GAP);
					TextBox textBox=new TextBox();
					textBox.Location=new Point(x,y);
					textBox.Size=new Size(WIDTH_DATE,UiGrid.FIELD_HEIGHT);
					textBox.Name="textDate"+i.ToString()+"_"+slot.ToString();
					textBox.TabIndex=tabIndex++;
					textBox.ContextMenuStrip=_contextMenuDate;
					textBox.Validating+=TextBoxValidating;
					textBox.TextChanged+=textDate_TextChanged;
					Controls.Add(textBox);
					UI.Button butEdit=new UI.Button();
					butEdit.Location=new Point(textBox.Right+UiGrid.ITEM_GAP,y);
					butEdit.Size=new Size(WIDTH_EDIT,UiGrid.FIELD_HEIGHT);
					butEdit.Text="Edit";
					butEdit.Name="butEdit"+i.ToString()+"_"+slot.ToString();
					butEdit.TabIndex=tabIndex++;
					butEdit.Click+=butEdit_Click;
					Controls.Add(butEdit);
					UI.Button butRemove=new UI.Button();
					butRemove.Location=new Point(butEdit.Right+UiGrid.ITEM_GAP,y);
					butRemove.Size=new Size(WIDTH_REMOVE,UiGrid.FIELD_HEIGHT);
					butRemove.Text="Remove";
					butRemove.Name="butRemove"+i.ToString()+"_"+slot.ToString();
					butRemove.TabIndex=tabIndex++;
					butRemove.Click+=butRemove_Click;
					Controls.Add(butRemove);
					DateSlot dateSlot=new DateSlot();
					dateSlot.CategoryRow=categoryRow;
					dateSlot.TextBox=textBox;
					dateSlot.ButEdit=butEdit;
					dateSlot.ButRemove=butRemove;
					textBox.Tag=dateSlot;
					butEdit.Tag=dateSlot;
					butRemove.Tag=dateSlot;
					categoryRow.ListDateSlots.Add(dateSlot);
				}
				_listCategoryRows.Add(categoryRow);
				y+=UiGrid.PITCH;
			}
			labelMostRecent.Visible=_listCategoryRows.Count>0;
			labelPrevious.Visible=_listCategoryRows.Count>0;
			int yBottom=y-UiGrid.ROW_GAP;//the last row's bottom
			if(_listCategoryRows.Count==0) {
				Label labelNone=new Label();
				labelNone.Location=new Point(UiGrid.PAD,y);
				labelNone.Size=new Size(ClientSize.Width-2*UiGrid.PAD,33);
				labelNone.Text=Lan.g(this,"No code group is marked Show In History. Set up the rows in Setup, Chart, Code Groups.");
				labelNone.Name="labelNoCategories";
				Controls.Add(labelNone);
				yBottom=labelNone.Bottom;
			}
			butSave.TabIndex=tabIndex;
			butSave.Location=new Point(ClientSize.Width-UiGrid.PAD-butSave.Width,yBottom+UiGrid.SECTION_GAP);
			ClientSize=new Size(ClientSize.Width,butSave.Bottom+UiGrid.PAD);
		}

		private void FormInsHistSetup_Load(object sender,EventArgs e) {
			if(!InsuranceReadsL.TryRead(this,() => _insHistShown=InsHistDates.GetShown(_patNum,_insSub.InsSubNum,_listCategoryRows.Select(x => x.InsHistCategory).ToList()))) {
				DialogResult=DialogResult.Cancel;
				return;
			}
			if(_insHistShown.HasOtherRows) {
				MsgBox.Show(this,"The code groups that are shown in history were changed just now. Please open Insurance History again.");
				DialogResult=DialogResult.Cancel;
				return;
			}
			for(int i=0;i<_listCategoryRows.Count;i++) {
				CategoryRow categoryRow=_listCategoryRows[i];
				List<Procedure> listProcedures=_insHistShown.DictProceduresByRow[categoryRow.InsHistCategory.Key];
				if(_insHistShown.HashSetRowsWithoutCode.Contains(categoryRow.InsHistCategory.Key)) {
					//Its dates show, but a new one can't be saved (ApplyActions says so).
					toolTip.SetToolTip(categoryRow.Label,Lan.g(this,"The code group has no valid History Proc Code. Set it in Setup, Chart, Code Groups."));
				}
				for(int slot=0;slot<categoryRow.ListDateSlots.Count;slot++) {
					DateSlot dateSlot=categoryRow.ListDateSlots[slot];
					dateSlot.InsHistBox=new InsHistBox();
					if(slot<listProcedures.Count) {
						dateSlot.InsHistBox.ProcedureLoaded=listProcedures[slot];
					}
					FillSlot(dateSlot);
				}
			}
		}

		///<summary>Shows the date a box loaded with and sets what can be done with it.</summary>
		private void FillSlot(DateSlot dateSlot) {
			TextBox textBox=dateSlot.TextBox;
			DateTime dateLoaded=dateSlot.InsHistBox.GetDateLoaded();
			textBox.Text=dateLoaded==DateTime.MinValue ? "" : dateLoaded.ToShortDateString();
			if(dateSlot.InsHistBox.IsReadOnly()) {
				textBox.ReadOnly=true;
				toolTip.SetToolTip(textBox,Lan.g(this,"From a completed procedure on")+" "+dateLoaded.ToShortDateString()+"; "
					+Lan.g(this,"edit it in the Chart."));
			}
			SetButtons(dateSlot);
		}

		///<summary>Edit is available for an empty box and for an EO date. Remove only when there is a date to remove. Completed dates allow neither.
		///</summary>
		private void SetButtons(DateSlot dateSlot) {
			bool canChange=dateSlot.TextBox.Enabled && !dateSlot.TextBox.ReadOnly;
			dateSlot.ButEdit.Enabled=canChange;
			dateSlot.ButRemove.Enabled=canChange && dateSlot.TextBox.Text.Trim()!="";
		}

		private void textDate_TextChanged(object sender,EventArgs e) {
			if(((Control)sender).Tag is DateSlot dateSlot && dateSlot.InsHistBox!=null) {
				SetButtons(dateSlot);
			}
		}

		private void butEdit_Click(object sender,EventArgs e) {
			EditDate((DateSlot)((Control)sender).Tag);
		}

		private void butRemove_Click(object sender,EventArgs e) {
			RemoveDate((DateSlot)((Control)sender).Tag);
		}

		private void contextMenuDate_Popup(object sender,EventArgs e) {
			DateSlot dateSlot=_contextMenuDate.SourceControl?.Tag as DateSlot;
			_menuItemEdit.Enabled=dateSlot!=null && dateSlot.ButEdit.Enabled;
			_menuItemRemove.Enabled=dateSlot!=null && dateSlot.ButRemove.Enabled;
		}

		private void menuItemEdit_Click(object sender,EventArgs e) {
			if(_contextMenuDate.SourceControl?.Tag is DateSlot dateSlot) {
				EditDate(dateSlot);
			}
		}

		private void menuItemRemove_Click(object sender,EventArgs e) {
			if(_contextMenuDate.SourceControl?.Tag is DateSlot dateSlot) {
				RemoveDate(dateSlot);
			}
		}

		///<summary>Picks a date for the box from a calendar. Changing an EO date needs ProcExistingEdit; it is checked here so the user finds out
		///early, and again when saving.</summary>
		private void EditDate(DateSlot dateSlot) {
			if(!dateSlot.ButEdit.Enabled) {
				return;
			}
			Procedure procedure=dateSlot.InsHistBox.ProcedureLoaded;
			if(procedure!=null && !Security.IsAuthorized(EnumPermType.ProcExistingEdit,Procedures.GetDateForPermCheck(procedure))) {
				return;
			}
			DateTime date=PIn.Date(dateSlot.TextBox.Text);
			if(date.Year<1880 || date.Year>2100) {
				date=DateTime.Today;
			}
			using FormCalendar formCalendar=new FormCalendar();
			formCalendar.MinDate=new DateTime(1880,1,1);
			formCalendar.DateSelected=date;
			if(formCalendar.ShowDialog()!=DialogResult.OK) {
				return;
			}
			DateTime dateSelected=formCalendar.DateSelected;//A local copy: the form is a marshal-by-reference object.
			dateSlot.TextBox.Text=dateSelected.ToShortDateString();
		}

		///<summary>Clears the box. The EO procedure is deleted when the user saves and confirms. Needs ProcDelete with its date restrictions.</summary>
		private void RemoveDate(DateSlot dateSlot) {
			if(!dateSlot.ButRemove.Enabled) {
				return;
			}
			Procedure procedure=dateSlot.InsHistBox.ProcedureLoaded;
			if(procedure!=null && !Security.IsAuthorized(EnumPermType.ProcDelete,Procedures.GetDateForPermCheck(procedure))) {
				return;
			}
			dateSlot.TextBox.Text="";
		}

		///<summary>Reads the date boxes into the InsHistBoxes. Returns false after a message when a date is not valid.</summary>
		private bool ReadDates() {
			for(int i=0;i<_listCategoryRows.Count;i++) {
				for(int slot=0;slot<_listCategoryRows[i].ListDateSlots.Count;slot++) {
					DateSlot dateSlot=_listCategoryRows[i].ListDateSlots[slot];
					if(!dateSlot.TextBox.Enabled || dateSlot.InsHistBox.IsReadOnly()) {
						continue;
					}
					string text=dateSlot.TextBox.Text.Trim();
					if(text=="") {
						dateSlot.InsHistBox.DateEntered=DateTime.MinValue;
						continue;
					}
					if(!DateTime.TryParse(text,out DateTime dateEntry)) {
						MsgBox.Show(this,"Invalid date");
						return false;
					}
					if(dateEntry.Year<1880 || dateEntry.Year>2100) {
						MsgBox.Show(this,"Invalid date. Valid dates between 1880 and 2100");
						return false;
					}
					dateSlot.InsHistBox.DateEntered=dateEntry.Date;
				}
			}
			return true;
		}

		private void TextBoxValidating(object sender,System.ComponentModel.CancelEventArgs e) {
			if(sender.GetType()!=typeof(TextBox)) {
				return;
			}
			TextBox textBox=(TextBox)sender;
			//If its disabled, read-only or empty return.
			if(!textBox.Enabled || textBox.ReadOnly || string.IsNullOrEmpty(textBox.Text)) {
				return;
			}
			bool allNums=true;
			for(int i=0;i<textBox.Text.Length;i++) {
				if(!Char.IsNumber(textBox.Text,i)) {
					allNums=false;
				}
			}
			if(CultureInfo.CurrentCulture.TwoLetterISOLanguageName=="en") {
				if(allNums) {
					if(textBox.Text.Length==6) {
						textBox.Text=textBox.Text.Substring(0,2)+"/"+textBox.Text.Substring(2,2)+"/"+textBox.Text.Substring(4,2);
					}
					else if(textBox.Text.Length==8) {
						textBox.Text=textBox.Text.Substring(0,2)+"/"+textBox.Text.Substring(2,2)+"/"+textBox.Text.Substring(4,4);
					}
				}
			}
			try {
				textBox.Text=DateTime.Parse(textBox.Text).ToString("d");//will throw exception if invalid
			}
			catch(Exception ex) {
				//We don't want a full exception, just a popup.  Save will block them from putting invalid data in the db.
				ex.DoNothing();
				MsgBox.Show(this,"Invalid date.");
				return;
			}
			if(DateTime.Parse(textBox.Text).Year<1880 || DateTime.Parse(textBox.Text).Year>2100) {
				MsgBox.Show("Valid dates between 1880 and 2100");
				return;
			}
		}

		private void butSave_Click(object sender,EventArgs e) {
			if(!ReadDates()) {
				return;
			}
			List<InsHistAction> listActions=new List<InsHistAction>();
			for(int i=0;i<_listCategoryRows.Count;i++) {
				CategoryRow categoryRow=_listCategoryRows[i];
				List<InsHistBox> listInsHistBoxes=categoryRow.ListDateSlots.Select(x => x.InsHistBox).ToList();
				listActions.AddRange(InsHistDates.GetActions(categoryRow.InsHistCategory,listInsHistBoxes,out string error));
				if(error!="") {
					MessageBox.Show(error);
					return;
				}
			}
			for(int i=0;i<listActions.Count;i++) {
				if(InsHistDates.TryGetPermission(listActions[i],out EnumPermType enumPermType,out DateTime dateForPermCheck)
					&& !Security.IsAuthorized(enumPermType,dateForPermCheck))
				{
					return;
				}
			}
			List<InsHistAction> listActionsRemove=listActions.FindAll(x => x.ActionType==InsHistActionType.Remove);
			if(listActionsRemove.Count>0) {
				string message=Lan.g(this,"Removing these dates deletes the Existing Other procedure with that date for this patient:")+"\r\n"
					+string.Join("\r\n",listActionsRemove.Select(x => x.InsHistCategory.Description+": "+x.Procedure.ProcDate.ToShortDateString()))
					+"\r\n"+Lan.g(this,"Continue?");
				if(MessageBox.Show(message,"",MessageBoxButtons.YesNo)!=DialogResult.Yes) {
					return;
				}
			}
			if(listActions.Count==0) {
				DialogResult=DialogResult.OK;
				return;
			}
			List<string> listMessages=new List<string>();
			Patient patient=ProceduresArea.IsOn() ? new Patient { PatNum=_patNum } : Patients.GetPat(_patNum);//the API reads what else it needs
			using IDisposable shown=OpenPmsDentalBusiness.Api.Rows.ShownRecords.OfETag(OpenPmsDentalBusiness.Api.ApiOperations.SaveProcedureInsuranceHistory,_insHistShown.ETag).Begin();
			if(!ProceduresQuestionL.TrySave(this,() => listMessages=InsHistDates.ApplyActions(patient,_insSub,listActions,_insHistShown.ListClaimProcs))) {//MA-ROUTE-PROC
				return;
			}
			if(!ProceduresArea.IsOn()) {//else they came with the save's answer
				List<Procedure> listProceduresAfter=InsHistDates.GetProcsForInsSub(_patNum,_insSub.InsSubNum,out List<ClaimProc> _);
				listMessages.AddRange(InsHistDates.GetNotesForHiddenDates(listActions,listProceduresAfter));
			}
			if(listMessages.Count>0) {
				MessageBox.Show(string.Join("\r\n",listMessages));
			}
			DialogResult=DialogResult.OK;
		}

		///<summary>The controls of one row.</summary>
		private class CategoryRow {
			///<summary>The code group (and quadrant) the row comes from.</summary>
			public InsHistCategory InsHistCategory;
			public Label Label;
			///<summary>Most recent first.</summary>
			public List<DateSlot> ListDateSlots=new List<DateSlot>();
		}

		///<summary>One date box with its buttons.</summary>
		private class DateSlot {
			public CategoryRow CategoryRow;
			public TextBox TextBox;
			public UI.Button ButEdit;
			public UI.Button ButRemove;
			///<summary>Set on load.</summary>
			public InsHistBox InsHistBox;
		}
	}
}
