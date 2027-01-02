// API-2: draws a WorkflowForm (docs/specs/openpms-api-mode.md, section 3.7.1) as rows of labels and fields on the layout grid (UI-12) in a
// scrolling panel, and reads what the user typed back into the form's fields. Used by the form windows and the Settings tab. Logic stays in
// OpenPmsDentalBusiness.Api.Workflow; this only draws and reads.
// SEAT-DATE-3: a ReferenceList setting of the settings catalog is the records' names with Edit..., which opens Edit Setting (as the other Setup windows
// edit such a setting) through the catalog (WorkflowSettingsCatalog.EditReferenceList).
// A colour of the settings catalog (docs/specs/api-practice-settings.md, section 3.1) is the same field as in Edit Setting (SettingColorBox).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Media;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Workflow;
using WpfControls.UI;

namespace OpenPmsDental {
	///<summary>What the Workflow windows need from the program, so the windows can be drawn with fictional values in the gallery: the API (on a background
	///thread), what the user may do, the practice's time, and the program's names and pick lists.</summary>
	public sealed class WorkflowWindowContext {
		///<summary>Makes the loader (opens the session if needed); called on a background thread.</summary>
		public Func<WorkflowLoader> FuncCreateLoader { get; set; }=() => throw new InvalidOperationException("No OpenPMS API.");
		public WorkflowAccess Access { get; set; }=new WorkflowAccess(new HashSet<string>(),x => false);
		public WorkflowTime Time { get; set; }=WorkflowTime.Utc;
		public bool HasClinics { get; set; }
		public Func<long?,string> FuncClinicName { get; set; }=x => x==null ? "" : "#"+x.Value.ToString(CultureInfo.InvariantCulture);
		public Func<long?,string> FuncUserName { get; set; }=x => x==null ? "" : "#"+x.Value.ToString(CultureInfo.InvariantCulture);
		public Func<long?,string> FuncPatientName { get; set; }=x => x==null ? "" : "#"+x.Value.ToString(CultureInfo.InvariantCulture);
		///<summary>NAMES (record-names.md, section 6): reads the names of the records run items are about (RecordNameReader.ReadAsSeen), off the UI thread;
		///none by default (the grids then have no About column).</summary>
		public Func<IEnumerable<(RecordKind kind,long num)>,RecordNameBook>? FuncReadNames { get; set; }
		///<summary>NAMES: opens a record a run item is about, on a double-click (the main window's OpenRecordName); null opens nothing.</summary>
		public Action<RecordName>? ActionOpenRecord { get; set; }
		///<summary>The choices of a Reference field (number, text), the program's records; the templates and jobs are set by the window.</summary>
		public Func<WorkflowReferenceKind,List<KeyValuePair<long,string>>> FuncChoices { get; set; }=x => new List<KeyValuePair<long,string>>();
		///<summary>Lets the user pick a patient (the program's Select Patient); 0 when cancelled.</summary>
		public Func<long> FuncSelectPatient { get; set; }=() => 0;
		///<summary>SEAT-DATE-3: lets the user pick procedure codes (the program's Procedure Codes in selection mode, several at once), the ProcCodes
		///picked, empty when cancelled; null where nothing can be picked (the code groups window then has no picker).</summary>
		public Func<List<string>>? FuncPickProcCodes { get; set; }
		///<summary>SEAT-DATE-3: the practice's records the Settings tab's catalog entries name (a ReferenceList's names and Edit Setting's list); none
		///by default (the gallery gives fictional ones).</summary>
		public ApiSettingReferences References { get; set; }=ApiSettingReferences.None;
		///<summary>The patient selected in the program when the window opened, or 0.</summary>
		public long PatNumCurrent { get; set; }
		///<summary>False: the window loads nothing by itself (the gallery and the layout audit hand it what to show).</summary>
		public bool IsLoadAutomatic { get; set; }=true;
		///<summary>How often the Alerts and Runs tabs refresh while open (the program's alert interval); zero: never by themselves.</summary>
		public TimeSpan RefreshInterval { get; set; }
		///<summary>How often Workflow Setup asks for a run that Run now started, until it has ended.</summary>
		public TimeSpan RunFollowInterval { get; set; }=TimeSpan.FromSeconds(2);
		///<summary>Whether the user has been inactive too long for a timed refresh (it would keep the API session alive, 3.7.1).</summary>
		public Func<bool> FuncIsInactive { get; set; }=() => false;
		///<summary>API-2b (3.7.1; owner, 2026-12-02): why the API cannot serve workflow and what to do (WorkflowEntry), "" when it can. The window then
		///shows an empty state with it in its body, and loads nothing.</summary>
		public string UnavailableText { get; set; }="";
		///<summary>API-2b: looks again (Refresh on the empty state): the window's context now, its UnavailableText "" once the API serves workflow. Null
		///where nothing can look again (the gallery).</summary>
		public Func<System.Threading.Tasks.Task<WorkflowWindowContext>>? FuncRecheck { get; set; }
		///<summary>UI-ORG-1 (ui-organization.md, U9): the part the window shows, Daily (Alerts, Runs, History) or Setup (Jobs, Templates, Settings).
		///</summary>
		public WorkflowPart Part { get; set; }=WorkflowPart.Daily;
		///<summary>INSCHECK-TIME (consistency-fixes.md, section 3): the API takes the insurance check's times from Scheduled Processes (feature
		///PracticeSchedule), so a new insurance check job gets no schedule of its own.</summary>
		public bool IsPracticeScheduleServed { get; set; }
		///<summary>SP-RECALL: the API runs Recall Sync at Scheduled Processes' Recall Sync times (feature RecallSync), so a new Recall Sync job gets no
		///schedule of its own.</summary>
		public bool IsRecallSyncServed { get; set; }
		///<summary>INSCHECK-TIME: opens the program's Scheduled Processes (the job form's button for a job whose schedule is the practice's); null:
		///no button.</summary>
		public Action? ActionOpenScheduledProcesses { get; set; }
		///<summary>OS-DATA (od-service-jobs-api.md, section 4): the API takes claim snapshots at the run time of the program's Preferences (feature
		///ClaimSnapshot), so a new claim snapshot job gets no schedule of its own.</summary>
		public bool IsClaimSnapshotServed { get; set; }
		///<summary>OS-DATA: opens the program's Preferences at Family - General (the claim snapshot job's button); null: no button.</summary>
		public Action? ActionOpenPreferences { get; set; }
		///<summary>OS-DATA: opens the program's HIE Setup (an HIE export job's button); null: no button.</summary>
		public Action? ActionOpenHieSetup { get; set; }
		///<summary>OS-DATA: the action of the job form's button for a job type whose schedule is the practice's (null: none).</summary>
		public Action? GetActionOpenSetup(string jobType) {
			switch(PracticeJobs.GetSetupWindow(jobType)) {
				case PracticeSetupWindow.ScheduledProcesses:
					return ActionOpenScheduledProcesses;
				case PracticeSetupWindow.Preferences:
					return ActionOpenPreferences;
				case PracticeSetupWindow.HieSetup:
					return ActionOpenHieSetup;
			}
			return ActionOpenScheduledProcesses;
		}
		///<summary>The templates and jobs as pick lists for a Reference field (set by the window as it loads them).</summary>
		public List<KeyValuePair<long,string>> ListTemplates { get; } =new List<KeyValuePair<long,string>>();
		public List<KeyValuePair<long,string>> ListJobs { get; } =new List<KeyValuePair<long,string>>();

		public List<KeyValuePair<long,string>> GetChoices(WorkflowReferenceKind workflowReferenceKind) {
			switch(workflowReferenceKind) {
				case WorkflowReferenceKind.Template:
					return ListTemplates.ToList();
				case WorkflowReferenceKind.Job:
					return ListJobs.ToList();
			}
			return FuncChoices(workflowReferenceKind);
		}
	}

	///<summary>Draws the fields of a WorkflowForm into a scrolling panel: a label 6 px before each field, the labels right-aligned in one column, fields
	///23 px high at a 27 px pitch, check boxes in the field column with their text, groups as a bold title with their fields indented. A field's
	///description shows in the hint label while it has the focus.</summary>
	public sealed class WorkflowFormPanel {
		private readonly WorkflowForm _workflowForm;
		private readonly WorkflowWindowContext _workflowWindowContext;
		private readonly Dictionary<WorkflowField,FrameworkElement> _dictControls=new Dictionary<WorkflowField,FrameworkElement>();
		private readonly Dictionary<WorkflowField,Label> _dictRowsLabels=new Dictionary<WorkflowField,Label>();
		private readonly Dictionary<WorkflowField,string> _dictInitial=new Dictionary<WorkflowField,string>();
		private readonly Label? _labelHint;
		private readonly bool _isReadOnly;
		private readonly WorkflowSettingsCatalog? _workflowSettingsCatalog;
		///<summary>The records of each kind, read once for the form: several fields can pick from the same ones, and when they can't be read that is said once.</summary>
		private readonly Dictionary<WorkflowReferenceKind,List<KeyValuePair<long,string>>> _dictChoices=new Dictionary<WorkflowReferenceKind,List<KeyValuePair<long,string>>>();

		///<summary>The user typed or picked something, in a field or in the window of a field's Edit....</summary>
		public event EventHandler? Changed;
		public WorkflowForm Form { get { return _workflowForm; } }
		///<summary>The height the fields take (the panel scrolls beyond it).</summary>
		public double HeightContent { get; private set; }
		///<summary>The width of the label column.</summary>
		public double WidthLabels { get; private set; }

		///<summary>Draws the form into panel, whose width is widthContent (the fields end there). isReadOnly: nothing can be changed (the user may not).
		///</summary>
		public WorkflowFormPanel(WorkflowForm workflowForm,WorkflowWindowContext workflowWindowContext,PanelAutoScroll panel,double widthContent,
			Label? labelHint,bool isReadOnly,WorkflowSettingsCatalog? workflowSettingsCatalog=null)
		{
			_workflowSettingsCatalog=workflowSettingsCatalog;
			_workflowForm=workflowForm;
			_workflowWindowContext=workflowWindowContext;
			_labelHint=labelHint;
			_isReadOnly=isReadOnly;
			Draw(panel,widthContent);
		}

		///<summary>The width of a text in the program's body font, in device-independent pixels.</summary>
		public static double MeasureText(string text,bool isBold=false) {
			FormattedText formattedText=new FormattedText(text,CultureInfo.CurrentCulture,FlowDirection.LeftToRight,
				new Typeface(new FontFamily(UiTheme.FONT_FAMILY),FontStyles.Normal,isBold ? FontWeights.SemiBold : FontWeights.Normal,FontStretches.Normal),
				UiTheme.FONT_SIZE_BODY*96/72,Brushes.Black,1.0);
			return formattedText.WidthIncludingTrailingWhitespace;
		}

		///<summary>INSCHECK-TIME: the height of a text wrapped at maxWidth in the program's body font, in device-independent pixels.</summary>
		public static double MeasureTextHeight(string text,double maxWidth) {
			FormattedText formattedText=new FormattedText(text,CultureInfo.CurrentCulture,FlowDirection.LeftToRight,
				new Typeface(new FontFamily(UiTheme.FONT_FAMILY),FontStyles.Normal,FontWeights.Normal,FontStretches.Normal),
				UiTheme.FONT_SIZE_BODY*96/72,Brushes.Black,1.0);
			formattedText.MaxTextWidth=Math.Max(1,maxWidth);
			return formattedText.Height;
		}

		private void Draw(PanelAutoScroll panel,double widthContent) {
			panel.Items.Clear();
			double widthInner=widthContent-UiGrid.SCROLL_BAR-UiGrid.PAD;
			List<WorkflowField> listShown=_workflowForm.ListFields.Where(x => x.Kind!=WorkflowFieldKind.Boolean && x.Kind!=WorkflowFieldKind.Group).ToList();
			double widthWidest=listShown.Count==0 ? 0 : listShown.Max(x => MeasureText(x.Title)+x.Depth*UiGrid.LABEL_LEAD)+4;
			//The label column is at most half the content (UI-12, LABEL_CAP); a longer label wraps onto two lines.
			WidthLabels=Math.Ceiling(Math.Min(widthInner*UiGrid.LABEL_CAP,Math.Max(UiGrid.WIDE_FIELD,widthWidest))/UiGrid.SNAP)*UiGrid.SNAP;
			double xField=UiGrid.PAD+WidthLabels+UiGrid.LABEL_GAP;
			double widthField=widthInner-xField;
			double y=UiGrid.PAD;
			foreach(WorkflowField workflowField in _workflowForm.ListFields) {
				double xLabel=UiGrid.PAD+workflowField.Depth*UiGrid.LABEL_LEAD;
				if(workflowField.Kind==WorkflowFieldKind.Group) {
					Label labelGroup=NewLabel(workflowField.Title,xLabel,y,widthInner-xLabel,UiGrid.FIELD_HEIGHT,isBold:true);
					labelGroup.HAlign=HorizontalAlignment.Left;
					panel.Items.Add(labelGroup);
					y+=UiGrid.PITCH;
					continue;
				}
				double heightRow=GetHeight(workflowField);
				bool isWrapLabel=MeasureText(workflowField.Title)>WidthLabels-workflowField.Depth*UiGrid.LABEL_LEAD-4;
				if(isWrapLabel) {
					heightRow=Math.Max(heightRow,UiGrid.FIELD_HEIGHT*2-UiGrid.ROW_GAP);
				}
				if(workflowField.Kind!=WorkflowFieldKind.Boolean) {
					Label label=NewLabel(workflowField.Title,xLabel,y,UiGrid.PAD+WidthLabels-xLabel,heightRow,isBold:false);
					label.HAlign=HorizontalAlignment.Right;
					label.VAlign=heightRow>UiGrid.FIELD_HEIGHT && !isWrapLabel ? VerticalAlignment.Top : VerticalAlignment.Center;
					label.IsWrap=isWrapLabel;
					if(workflowField.Description!="") {
						label.ToolTip=workflowField.Description;
					}
					panel.Items.Add(label);
				}
				FrameworkElement frameworkElement=NewControl(workflowField,widthField,heightRow);
				frameworkElement.Margin=new Thickness(xField,y,0,0);
				frameworkElement.HorizontalAlignment=HorizontalAlignment.Left;
				frameworkElement.VerticalAlignment=VerticalAlignment.Top;
				frameworkElement.IsKeyboardFocusWithinChanged+=(sender,e) => ShowHint(workflowField,(bool)e.NewValue);
				panel.Items.Add(frameworkElement);
				_dictControls[workflowField]=frameworkElement;
				_dictInitial[workflowField]=GetState(workflowField);
				RaiseChangedOf(frameworkElement);//from here on: what is filled in above is no change
				y+=heightRow+UiGrid.ROW_GAP;
			}
			if(_workflowForm.IsTruncated) {
				panel.Items.Add(NewLabel("This setting has more parts than Open PMS shows; the rest are kept as they are.",UiGrid.PAD,y,widthInner-UiGrid.PAD,
					UiGrid.FIELD_HEIGHT,isBold:false));
				y+=UiGrid.PITCH;
			}
			HeightContent=y+UiGrid.PAD-UiGrid.ROW_GAP;
		}

		///<summary>Changed for what the user does in the field. A field with Edit... raises it as its window closes with OK.</summary>
		private void RaiseChangedOf(FrameworkElement frameworkElement) {
			switch(frameworkElement) {
				case CheckBox checkBox:
					checkBox.Click+=(sender,e) => RaiseChanged();
					break;
				case ListBox listBox:
					listBox.SelectionChangeCommitted+=(sender,e) => RaiseChanged();
					break;
				case ComboBox comboBox:
					comboBox.SelectionTrulyChanged+=(sender,e) => RaiseChanged();
					break;
				case TextBox textBox:
					textBox.TextChanged+=(sender,e) => RaiseChanged();
					break;
				case SettingColorBox settingColorBox:
					settingColorBox.TextChanged+=(sender,e) => RaiseChanged();
					break;
			}
		}

		private void RaiseChanged() {
			Changed?.Invoke(this,EventArgs.Empty);
		}

		private static double GetHeight(WorkflowField workflowField) {
			switch(workflowField.Kind) {
				case WorkflowFieldKind.TextMultiline:
				case WorkflowFieldKind.TextList:
					return UiGrid.FIELD_HEIGHT*3+UiGrid.ROW_GAP*2;
				case WorkflowFieldKind.ReadOnlyJson:
					return workflowField.Text.Length>80 ? UiGrid.FIELD_HEIGHT*2+UiGrid.ROW_GAP : UiGrid.FIELD_HEIGHT;
				case WorkflowFieldKind.Choices:
					//A list of check boxes, every choice seen at once up to six (then it scrolls).
					return Math.Min(6,Math.Max(1,workflowField.ListChoices.Count))*HeightListItem+UiGrid.ROW_GAP+2;
			}
			return UiGrid.FIELD_HEIGHT;
		}

		///<summary>The height of one item of a list of check boxes.</summary>
		private const int HeightListItem=18;

		private static Label NewLabel(string text,double x,double y,double width,double height,bool isBold) {
			Label label=new Label();
			label.Text=text;
			label.Width=Math.Max(1,width);
			label.Height=height;
			label.Margin=new Thickness(x,y,0,0);
			label.HorizontalAlignment=HorizontalAlignment.Left;
			label.VerticalAlignment=VerticalAlignment.Top;
			label.VAlign=VerticalAlignment.Center;
			label.IsBold=isBold;
			return label;
		}

		private bool IsEditable(WorkflowField workflowField) {
			if(workflowField.Kind==WorkflowFieldKind.ReferenceList && _workflowSettingsCatalog==null) {
				return false;//SEAT-DATE-3: only the settings catalog's form edits a list of records
			}
			return !_isReadOnly && workflowField.IsEditable;
		}

		private FrameworkElement NewControl(WorkflowField workflowField,double widthField,double heightRow) {
			bool isEditable=IsEditable(workflowField);
			switch(workflowField.Kind) {
				case WorkflowFieldKind.Boolean: {
					CheckBox checkBox=new CheckBox();
					checkBox.Text=workflowField.Title;
					checkBox.Checked=workflowField.IsChecked;
					checkBox.CheckAlign=EnumCheckAlign.MiddleLeft;
					checkBox.Width=widthField;
					checkBox.Height=UiGrid.FIELD_HEIGHT;
					checkBox.IsEnabled=isEditable;
					if(workflowField.Description!="") {
						checkBox.ToolTip=workflowField.Description;
					}
					return checkBox;
				}
				case WorkflowFieldKind.Color: {
					SettingColorBox settingColorBox=new SettingColorBox();
					settingColorBox.TextDefault=_workflowSettingsCatalog?.GetDefaultText(workflowField)??"";
					settingColorBox.Text=workflowField.Text;
					settingColorBox.ReadOnly=!isEditable;
					return settingColorBox;
				}
				case WorkflowFieldKind.Choices: {
					ListBox listBox=new ListBox();
					listBox.SelectionMode=SelectionMode.CheckBoxes;
					listBox.Width=widthField;
					listBox.Height=heightRow;
					for(int i=0;i<workflowField.ListChoices.Count;i++) {
						listBox.Items.Add(WorkflowView.Words(workflowField.ListChoices[i]),workflowField.ListChoices[i]);
						if(workflowField.ListSelected.Contains(workflowField.ListChoices[i])) {
							listBox.SetSelected(i,true);
						}
					}
					listBox.IsEnabled=isEditable;
					return listBox;
				}
				case WorkflowFieldKind.Choice:
				case WorkflowFieldKind.Reference: {
					ComboBox comboBox=new ComboBox();
					comboBox.Width=widthField;
					comboBox.Height=UiGrid.FIELD_HEIGHT;
					FillCombo(comboBox,workflowField);
					comboBox.IsEnabled=isEditable;
					return comboBox;
				}
				case WorkflowFieldKind.ReferenceList: {
					//SEAT-DATE-3: the records' names, as many as fit, every name in the tool tip; Edit... opens Edit Setting.
					//A plain grid: the program's Panel draws a 1-pixel border inside its size, which cut the button's right and bottom edges.
					System.Windows.Controls.Grid panelRecords=new System.Windows.Controls.Grid();
					panelRecords.Width=widthField;
					panelRecords.Height=UiGrid.FIELD_HEIGHT;
					Label labelSummary=NewLabel("",0,0,widthField-75-UiGrid.LABEL_GAP,UiGrid.FIELD_HEIGHT,isBold:false);
					SetRecordsSummary(workflowField,labelSummary);
					panelRecords.Children.Add(labelSummary);
					_dictRowsLabels[workflowField]=labelSummary;
					Button button=new Button();
					button.Text="Edit...";
					button.Width=75;
					button.Height=UiGrid.FIELD_HEIGHT;
					button.Margin=new Thickness(widthField-75,0,0,0);
					button.HorizontalAlignment=HorizontalAlignment.Left;
					button.VerticalAlignment=VerticalAlignment.Top;
					button.IsEnabled=isEditable;
					button.Click+=(sender,e) => EditReferenceList(workflowField);
					panelRecords.Children.Add(button);
					return panelRecords;
				}
				case WorkflowFieldKind.Rows:
				case WorkflowFieldKind.ProcedureCodeGroups: {
					//A plain grid: the program's Panel draws a 1-pixel border inside its size, which cut the button's right and bottom edges.
					System.Windows.Controls.Grid panelRows=new System.Windows.Controls.Grid();
					panelRows.Width=widthField;
					panelRows.Height=UiGrid.FIELD_HEIGHT;
					Label labelSummary=NewLabel("",0,0,widthField-75-UiGrid.LABEL_GAP,UiGrid.FIELD_HEIGHT,isBold:false);
					labelSummary.Text=GetRowsSummary(workflowField,labelSummary.Width);
					panelRows.Children.Add(labelSummary);
					_dictRowsLabels[workflowField]=labelSummary;
					Button button=new Button();
					button.Text=isEditable ? "Edit..." : "View...";
					button.Width=75;
					button.Height=UiGrid.FIELD_HEIGHT;
					button.Margin=new Thickness(widthField-75,0,0,0);
					button.HorizontalAlignment=HorizontalAlignment.Left;
					button.VerticalAlignment=VerticalAlignment.Top;
					button.Click+=(sender,e) => {
						if(workflowField.Kind==WorkflowFieldKind.ProcedureCodeGroups) {
							EditCodeGroups(workflowField,isEditable);
							return;
						}
						EditRows(workflowField,isEditable);
					};
					panelRows.Children.Add(button);
					return panelRows;
				}
			}
			TextBox textBox=new TextBox();
			textBox.Width=GetTextWidth(workflowField,widthField);
			textBox.Height=heightRow;
			textBox.IsMultiline=heightRow>UiGrid.FIELD_HEIGHT;
			textBox.Text=workflowField.Text;
			textBox.ReadOnly=!isEditable;
			if(workflowField.MaxLength!=null && workflowField.MaxLength>0 && workflowField.Kind==WorkflowFieldKind.Text) {
				textBox.MaxLength=workflowField.MaxLength.Value;
			}
			if(!isEditable) {
				textBox.ColorText=UiTheme.GetColorWpf(EnumUiColor.TextSecondary);
			}
			if(workflowField.ReadOnlyReason!="") {
				textBox.ToolTip=workflowField.ReadOnlyReason;
			}
			return textBox;
		}

		///<summary>Narrow fields keep a narrow box (numbers, times, durations); text fields end at the content's right edge (UI-12).</summary>
		private static double GetTextWidth(WorkflowField workflowField,double widthField) {
			switch(workflowField.Kind) {
				case WorkflowFieldKind.Integer:
				case WorkflowFieldKind.Number:
				case WorkflowFieldKind.TimeOfDay:
				case WorkflowFieldKind.Duration:
				case WorkflowFieldKind.Date:
					return Math.Min(widthField,UiGrid.WIDE_FIELD);
				case WorkflowFieldKind.DateTime:
					return Math.Min(widthField,UiGrid.WIDE_FIELD*3/2);
			}
			return widthField;
		}

		private void FillCombo(ComboBox comboBox,WorkflowField workflowField) {
			if(workflowField.Kind==WorkflowFieldKind.Choice) {
				if(!workflowField.IsRequired) {
					comboBox.Items.Add("(none)","");
				}
				foreach(string choice in workflowField.ListChoices) {
					comboBox.Items.Add(WorkflowView.Words(choice),choice);
				}
				if(workflowField.Text!="" && !workflowField.ListChoices.Contains(workflowField.Text)) {
					comboBox.Items.Add(workflowField.Text,workflowField.Text);//a value this build does not know: kept
				}
				SelectByItem(comboBox,workflowField.Text);
				return;
			}
			//Reference
			comboBox.Items.Add("(none)","");
			if(!_dictChoices.TryGetValue(workflowField.ReferenceKind,out List<KeyValuePair<long,string>>? listChoices)) {
				listChoices=_workflowWindowContext.GetChoices(workflowField.ReferenceKind);
				_dictChoices[workflowField.ReferenceKind]=listChoices;
			}
			foreach(KeyValuePair<long,string> keyValuePair in listChoices) {
				comboBox.Items.Add(keyValuePair.Value,keyValuePair.Key.ToString(CultureInfo.InvariantCulture));
			}
			if(workflowField.Text!="" && !listChoices.Any(x => x.Key.ToString(CultureInfo.InvariantCulture)==workflowField.Text)) {
				comboBox.Items.Add("#"+workflowField.Text,workflowField.Text);
			}
			SelectByItem(comboBox,workflowField.Text);
		}

		private static void SelectByItem(ComboBox comboBox,string value) {
			for(int i=0;i<comboBox.Items.Count;i++) {
				if((comboBox.Items.GetObjectAt(i) as string)==value) {
					comboBox.SelectedIndex=i;
					return;
				}
			}
			if(comboBox.Items.Count>0) {
				comboBox.SelectedIndex=0;
			}
		}

		///<summary>The count of rows; SEAT-DATE-3: code groups by their names, as many as fit the width ("5 groups: Crowns, Bridges, ...").</summary>
		private static string GetRowsSummary(WorkflowField workflowField,double width) {
			int count=workflowField.ListRows.Count;
			if(workflowField.Kind==WorkflowFieldKind.ProcedureCodeGroups) {
				return ProcedureCodeGroupsEditor.GetSummary(ProcedureCodeGroupsEditor.GetNames(new JsonArray(workflowField.ListRows.Select(x => (JsonNode?)x.DeepClone()).ToArray())),
					x => MeasureText(x)<=width-4);
			}
			return count==0 ? "None" : count==1 ? "1 row" : count.ToString(CultureInfo.CurrentCulture)+" rows";
		}

		///<summary>SEAT-DATE-3: the code groups window on the field's groups; on OK the field takes them and is marked changed.</summary>
		private void EditCodeGroups(WorkflowField workflowField,bool isEditable) {
			JsonArray jsonArray=new JsonArray(workflowField.ListRows.Select(x => (JsonNode?)x.DeepClone()).ToArray());
			FrmProcedureCodeGroups frmProcedureCodeGroups=new FrmProcedureCodeGroups(workflowField.Title,jsonArray,isEditable,
				_workflowWindowContext.FuncPickProcCodes);
			if(!frmProcedureCodeGroups.ShowDialog() || !isEditable || frmProcedureCodeGroups.Result==null) {
				return;
			}
			workflowField.ListRows=frmProcedureCodeGroups.Result.Select(x => (JsonObject)x!.DeepClone()).ToList();
			workflowField.IsChanged=true;
			Label labelSummary=_dictRowsLabels[workflowField];
			labelSummary.Text=GetRowsSummary(workflowField,labelSummary.Width);
			RaiseChanged();
		}

		///<summary>SEAT-DATE-3: a ReferenceList field's records by their names, as many as fit the label ("A, B and 3 more"), all of them in its tool
		///tip.</summary>
		private void SetRecordsSummary(WorkflowField workflowField,Label labelSummary) {
			List<string> listNames=_workflowSettingsCatalog?.GetNames(workflowField)
				??workflowField.ListNums.Select(x => x.ToString(CultureInfo.CurrentCulture)).ToList();
			double width=labelSummary.Width;
			labelSummary.Text=ApiSettingOptionFilter.GetSummary(listNames,x => MeasureText(x)<=width-4);
			string all=string.Join(", ",listNames);
			labelSummary.ToolTip=listNames.Count==0 ? null : all.Length>2000 ? all.Substring(0,2000)+"..." : all;
		}

		///<summary>SEAT-DATE-3: Edit Setting on a ReferenceList field's row; on OK the field takes the records checked and is marked changed.</summary>
		private void EditReferenceList(WorkflowField workflowField) {
			if(_workflowSettingsCatalog==null || !IsEditable(workflowField)) {
				return;
			}
			bool isChanged=_workflowSettingsCatalog.EditReferenceList(workflowField,(apiSettingsEditor,apiSettingRow) => {
				FrmApiSettingEdit frmApiSettingEdit=new FrmApiSettingEdit(apiSettingsEditor,apiSettingRow);
				frmApiSettingEdit.ShowDialog();
				return frmApiSettingEdit.IsDialogOK;
			});
			if(isChanged) {
				SetRecordsSummary(workflowField,_dictRowsLabels[workflowField]);
				RaiseChanged();
			}
		}

		private void EditRows(WorkflowField workflowField,bool isEditable) {
			if(workflowField.ItemSchema==null) {
				return;
			}
			FrmWorkflowRows frmWorkflowRows=new FrmWorkflowRows(workflowField.Title,workflowField.ItemSchema,workflowField.ListRows,_workflowWindowContext,
				workflowField.Depth+1,isEditable);
			if(!frmWorkflowRows.ShowDialog() || !isEditable) {
				return;
			}
			workflowField.ListRows=frmWorkflowRows.ListRows;
			workflowField.IsChanged=true;
			_dictRowsLabels[workflowField].Text=GetRowsSummary(workflowField,_dictRowsLabels[workflowField].Width);
			RaiseChanged();
		}

		private void ShowHint(WorkflowField workflowField,bool isFocused) {
			if(_labelHint==null) {
				return;
			}
			if(!isFocused) {
				return;
			}
			string hint=workflowField.Description;
			if(workflowField.ReadOnlyReason!="") {
				hint=hint=="" ? workflowField.ReadOnlyReason : hint+" "+workflowField.ReadOnlyReason;
			}
			_labelHint.Text=hint;
		}

		///<summary>The field's value as the control shows it now, to tell whether the user changed it.</summary>
		private string GetState(WorkflowField workflowField) {
			if(!_dictControls.TryGetValue(workflowField,out FrameworkElement? frameworkElement)) {
				return "";
			}
			switch(frameworkElement) {
				case CheckBox checkBox:
					return checkBox.Checked==true ? "1" : "0";
				case ListBox listBox:
					return string.Join(",",listBox.SelectedIndices.OrderBy(x => x).Select(x => listBox.Items.GetObjectAt(x) as string));
				case ComboBox comboBox:
					return comboBox.SelectedIndex<0 ? "" : comboBox.Items.GetObjectAt(comboBox.SelectedIndex) as string??"";
				case TextBox textBox:
					return textBox.Text;
				case SettingColorBox settingColorBox:
					return settingColorBox.Text;
			}
			return "";
		}

		///<summary>Reads what the user typed or picked into the form's fields (Text, IsChecked, ListSelected) and marks the changed ones.</summary>
		public void ReadInto() {
			foreach(KeyValuePair<WorkflowField,FrameworkElement> keyValuePair in _dictControls) {
				WorkflowField workflowField=keyValuePair.Key;
				if(!IsEditable(workflowField) || workflowField.Kind==WorkflowFieldKind.Rows || workflowField.Kind==WorkflowFieldKind.ProcedureCodeGroups
					|| workflowField.Kind==WorkflowFieldKind.ReferenceList)
				{
					continue;
				}
				string state=GetState(workflowField);
				if(state==_dictInitial[workflowField]) {
					continue;
				}
				workflowField.IsChanged=true;
				switch(keyValuePair.Value) {
					case CheckBox checkBox:
						workflowField.IsChecked=checkBox.Checked==true;
						break;
					case ListBox listBox:
						workflowField.ListSelected=listBox.SelectedIndices.OrderBy(x => x).Select(x => listBox.Items.GetObjectAt(x) as string??"").Where(x => x!="").ToList();
						break;
					default:
						workflowField.Text=state;
						break;
				}
			}
		}
	}
}
