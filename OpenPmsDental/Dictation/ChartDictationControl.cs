// SCRIBE-2b (docs/specs/scribe-structured-entry.md, section 4; docs/specs/scribing.md, 8.5; docs/port-notes/SCRIBE-2b.md): what the Chart's Dictation tab shows: the buttons
// that start and stop, the band that is read from the chair, the list of what was said (each line with its tick, its place, its code and what is to be looked at), what the
// line selected can be corrected with and what it asks, and Add to Chart, with how many it will plan, how many it will set complete and what those charge. It draws lines through IChartLine and knows neither the reader nor the database; the Chart module
// (ControlChart.Observations.cs) gives the lines and does what the buttons ask.
// It lays itself out, as the tab grows with the window: the list takes the height the rest leaves, and the band's text grows with it.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Text;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Speech;
using OpenPmsDentalBusiness.Speech.Charting;

namespace OpenPmsDental {
	///<summary>What the buttons under the list do to the line selected.</summary>
	public enum ChartDictationEdit {
		Tooth,
		Surfaces,
		Code,
		DoneHere,
		Remove,
		///<summary>What a double-click does: its window, or its code.</summary>
		Main,
	}

	public sealed class ChartDictationControl:Panel {
		///<summary>The tab at its smallest, at 96 dpi: the height everything is designed at.</summary>
		private const float HeightDesigned=236;
		private const int WidthLeast96=520;
		private const float FactorMax=1.45f;
		private const int CountChoices=3;
		private const string TextEmpty="What you dictate is listed here, to be checked and added to the chart.";
		private const string TextDictate="Dictate \u25BE";
		private const string TextStopRecorded="Stop and Send";
		private const string TextMore="More \u25BE";
		private const int HeightSummaryTwo96=30;
		private const string TextTicked="\u2611";
		private const string TextNotTicked="\u2610";
		private readonly Func<LayoutManagerForms> _funcLayoutManager;
		private readonly VoicePanelTexts _voicePanelTexts=new VoicePanelTexts();
		private readonly UI.Button butVoice;
		private readonly UI.Button butDictate;
		private readonly UI.Button butUndo;
		private readonly UI.Button butPause;
		private readonly Label labelProvider;
		private readonly UI.ComboBox comboProvider;
		private readonly PanelOD panelBand;
		private readonly UI.Button butCloseBand;
		private readonly GridOD gridLines;
		private readonly Label labelEmpty;
		private readonly UI.Button[] _arrayButtonsChoice=new UI.Button[CountChoices];
		private readonly UI.CheckBox checkChoice;
		private readonly UI.Button butOpen;
		private readonly UI.Button butTooth;
		private readonly UI.Button butSurfaces;
		private readonly UI.Button butCode;
		private readonly UI.Button butMore;
		private readonly UI.Button butRemove;
		private readonly UI.CheckBox checkDoneHere;
		private readonly UI.Button butThrowAway;
		private readonly Label labelSummary;
		private readonly UI.Button butAdd;
		private ObservationView _view=new ObservationView();
		private List<IChartLine> _listLines=new List<IChartLine>();
		private List<ChartLineChoice> _listChoices=new List<ChartLineChoice>();
		private string _keySelected="";
		private RectangleF _rectangleDot;
		private RectangleF _rectangleLevel;
		private float _level;
		private bool _isArranging;
		private bool _isFilling;
		private int _countButtonsChoice;
		private bool _hasCheckChoice;
		private int _widthShown=int.MaxValue;
		private bool _isRecordedOn;
		///<summary>Open, of the order selected.</summary>
		private ChartLineChoice? _choiceMain;
		private bool _isEditShown=true;
		///<summary>The menu open now, or opened last.</summary>
		private ContextMenuStrip? _contextMenuStrip;

		public ChartDictationControl(Func<LayoutManagerForms> funcLayoutManager) {
			_funcLayoutManager=funcLayoutManager;
			Name="chartDictationControl";
			BackColor=UiTheme.GetColor(EnumUiColor.Surface);
			butVoice=AddButton("butVoice",ObservationTexts.Start,0,(sender,e) => VoiceClick?.Invoke());
			butDictate=AddButton("butDictate",TextDictate,1,(sender,e) => DictateClicked());
			butUndo=AddButton("butUndo","Undo",2,(sender,e) => UndoClick?.Invoke());
			butPause=AddButton("butPause","Pause",3,(sender,e) => PauseClick?.Invoke());
			labelProvider=new Label { Name="labelProvider",Text="Dictated by",TextAlign=ContentAlignment.MiddleRight };
			Controls.Add(labelProvider);
			comboProvider=new UI.ComboBox { Name="comboProvider",TabIndex=4 };
			comboProvider.SelectionChangeCommitted+=(sender,e) => ProviderPicked?.Invoke(comboProvider.GetSelected<Provider>()?.ProvNum??0);
			Controls.Add(comboProvider);
			panelBand=new PanelOD { Name="panelBand",BackColor=UiTheme.GetColor(EnumUiColor.SurfaceSubtle),BorderStyle=BorderStyle.None,Visible=false };
			panelBand.Paint+=panelBand_Paint;
			Controls.Add(panelBand);
			butCloseBand=new UI.Button { Name="butCloseBand",Text="Close",TabIndex=5,Visible=false };
			butCloseBand.Click+=(sender,e) => CloseBandClick?.Invoke();
			panelBand.Controls.Add(butCloseBand);
			gridLines=new GridOD { Name="gridLines",Title="Dictated, not on the chart yet",TranslationName="TableDictatedLines",TitleVisible=false,TabIndex=6,WrapText=true };
			gridLines.CellClick+=gridLines_CellClick;
			gridLines.CellDoubleClick+=(sender,e) => EditClick?.Invoke(ChartDictationEdit.Main);
			gridLines.SelectionCommitted+=(sender,e) => LineSelected();
			Controls.Add(gridLines);
			labelEmpty=new Label { Name="labelEmpty",TextAlign=ContentAlignment.MiddleCenter,ForeColor=UiTheme.GetColor(EnumUiColor.TextSecondary),
				BackColor=UiTheme.GetColor(EnumUiColor.SurfaceRaised),Text=TextEmpty };
			Controls.Add(labelEmpty);
			labelEmpty.BringToFront();
			for(int i=0;i<CountChoices;i++) {
				int index=i;
				_arrayButtonsChoice[i]=AddButton("butChoice"+(i+1),"",7+i,(sender,e) => Choose(index));
				_arrayButtonsChoice[i].Visible=false;
			}
			checkChoice=new UI.CheckBox { Name="checkChoice",TabIndex=10,Visible=false };
			checkChoice.Click+=(sender,e) => ChooseCheck();
			Controls.Add(checkChoice);
			butOpen=AddButton("butOpen","Open",11,(sender,e) => EditClick?.Invoke(ChartDictationEdit.Main));
			butOpen.Visible=false;
			butTooth=AddButton("butTooth","Tooth",11,(sender,e) => EditClick?.Invoke(ChartDictationEdit.Tooth));
			butSurfaces=AddButton("butSurfaces","Surfaces",12,(sender,e) => EditClick?.Invoke(ChartDictationEdit.Surfaces));
			butCode=AddButton("butCode","Code",13,(sender,e) => EditClick?.Invoke(ChartDictationEdit.Code));
			butMore=AddButton("butMore",TextMore,14,(sender,e) => ShowOptions(butMore!,LineSelectedNow?.ListChanges??Array.Empty<ChartLineChoice>()));
			checkDoneHere=new UI.CheckBox { Name="checkDoneHere",Text="Done here",TabIndex=15 };
			checkDoneHere.Click+=(sender,e) => EditClick?.Invoke(ChartDictationEdit.DoneHere);
			Controls.Add(checkDoneHere);
			butRemove=AddButton("butRemove","Remove Line",16,(sender,e) => EditClick?.Invoke(ChartDictationEdit.Remove));
			butThrowAway=AddButton("butThrowAway","Throw Away",17,(sender,e) => ThrowAwayClick?.Invoke());
			labelSummary=new Label { Name="labelSummary",TextAlign=ContentAlignment.MiddleRight,ForeColor=UiTheme.GetColor(EnumUiColor.TextSecondary) };
			Controls.Add(labelSummary);
			butAdd=AddButton("butAdd","Add to Chart",18,(sender,e) => AddClick?.Invoke());
			Resize+=(sender,e) => Arrange();
			Disposed+=(sender,e) => _contextMenuStrip?.Dispose();
		}

		private UI.Button AddButton(string name,string text,int tabIndex,EventHandler eventHandler) {
			UI.Button button=new UI.Button { Name=name,Text=text,TabIndex=tabIndex };
			button.Click+=eventHandler;
			Controls.Add(button);
			return button;
		}

		#region What the Chart hears
		public event Action? VoiceClick;
		///<summary>One of Dictate's kinds; true for a treatment dictated of the planned procedure selected in the Chart.</summary>
		public event Action<DictationPlaceKind,bool>? DictateClick;
		///<summary>Stop and Send, while a recording for this list is under way.</summary>
		public event Action? StopRecordedClick;
		public event Action? UndoClick;
		public event Action? PauseClick;
		public event Action? CloseBandClick;
		public event Action? ThrowAwayClick;
		public event Action? AddClick;
		public event Action<long>? ProviderPicked;
		///<summary>Of LineSelectedNow.</summary>
		public event Action<ChartDictationEdit>? EditClick;
		///<summary>A line was ticked or unticked by a click.</summary>
		public event Action<IChartLine>? TickClick;
		public event Action<ChartLineChoice>? ChoiceClick;
		///<summary>Another line is selected, or none.</summary>
		public event Action? SelectedLineChanged;
		#endregion What the Chart hears

		///<summary>The line selected, null for none.</summary>
		public IChartLine? LineSelectedNow {
			get {
				return _listLines.Find(x => x.Key==_keySelected);
			}
		}

		///<summary>The one planned procedure selected in the Chart, as staff read it ("#3 MO D0000"); "" for none or several.</summary>
		public Func<string> FuncProcedureSelected { get; set; }=() => "";

		///<summary>For the tests: what the band draws, and where.</summary>
		public IReadOnlyList<PerioVoiceText> BandTexts {
			get {
				return _voicePanelTexts.ListTexts;
			}
		}

		#region Show
		///<summary>The providers who can have dictated, and the one who did (0: not known).</summary>
		public void ShowProviders(IReadOnlyList<Provider> listProviders,long provNum) {
			if(!comboProvider.Items.GetAll<Provider>().Select(x => x.ProvNum).SequenceEqual(listProviders.Select(x => x.ProvNum))) {
				comboProvider.Items.Clear();
				foreach(Provider provider in listProviders) {
					comboProvider.Items.Add(provider.Abbr,provider);
				}
			}
			comboProvider.SelectedIndex=listProviders.ToList().FindIndex(x => x.ProvNum==provNum);
		}

		///<summary>The buttons at the top and the band. canVoice: the API transcribes live phrases; unavailableText: why nothing can be dictated now, "" when it can.
		///dictationRecorded: a recording for this list, null for none; while it records, Dictate stops and sends it, and Pause pauses it.</summary>
		public void ShowSession(ObservationView view,ObservationSession? session,bool isOn,bool canVoice,string unavailableText,bool canUndo,DictationRecorded? dictationRecorded=null) {
			_isRecordedOn=dictationRecorded?.State==DictationFlowState.Recording;
			_view=view;
			PerioVoiceState state=session?.State??PerioVoiceState.Off;
			SetText(butVoice,isOn ? ObservationTexts.Stop : ObservationTexts.Start);
			butVoice.Enabled=isOn ? state!=PerioVoiceState.Finishing : canVoice && unavailableText=="" && !_isRecordedOn;
			butDictate.Enabled=_isRecordedOn || (!isOn && unavailableText=="");
			SetText(butDictate,_isRecordedOn ? TextStopRecorded : TextDictate);
			//Why a button is greyed is said where the list would be: a greyed button shows no tool tip.
			labelEmpty.Text=unavailableText!="" ? unavailableText : TextEmpty+(canVoice || isOn ? "" : "\r\n"+DictationHost.TextPerioNotServed);
			butUndo.Enabled=canUndo && state!=PerioVoiceState.Finishing && state!=PerioVoiceState.Starting;
			butPause.Enabled=_isRecordedOn || state==PerioVoiceState.Listening || state==PerioVoiceState.Paused;
			SetText(butPause,state==PerioVoiceState.Paused || (_isRecordedOn && dictationRecorded!.IsPaused) ? "Resume" : "Pause");
			comboProvider.Enabled=!isOn;
			butCloseBand.Visible=view.HasClose;
			panelBand.Visible=view.IsShown;
			Arrange();
			panelBand.Invalidate();
		}

		private static void SetText(UI.Button button,string text) {
			if(button.Text!=text) {
				button.Text=text;
			}
		}

		///<summary>The level, 0 to 1, about ten times a second.</summary>
		public void ShowLevel(float level) {
			if(Math.Abs(level-_level)<0.01f) {
				return;
			}
			_level=level;
			panelBand.Invalidate(Rectangle.Ceiling(_rectangleLevel));
		}

		///<summary>The lines as they are now. The line selected stays selected while it is there; keyToShow: the key of a new line to bring into sight, "" for none.</summary>
		public void ShowLines(IReadOnlyList<IChartLine> listLines,string keyToShow) {
			_listLines=listLines.ToList();
			if(LineSelectedNow==null) {
				_keySelected="";
			}
			_isFilling=true;
			try {
				int scroll=gridLines.ScrollValue;
				gridLines.BeginUpdate();
				gridLines.Columns.Clear();
				gridLines.Columns.Add(new GridColumn(Lan.g("TableDictatedLines","Add"),30,HorizontalAlignment.Center));
				gridLines.Columns.Add(new GridColumn(Lan.g("TableDictatedLines","Tooth"),40));
				gridLines.Columns.Add(new GridColumn(Lan.g("TableDictatedLines","Surf"),46));
				gridLines.Columns.Add(new GridColumn(Lan.g("TableDictatedLines","Kind"),88));
				gridLines.Columns.Add(new GridColumn(Lan.g("TableDictatedLines","Code"),48));
				gridLines.Columns.Add(new GridColumn(Lan.g("TableDictatedLines","Description"),100) { IsWidthDynamic=true });
				gridLines.Columns.Add(new GridColumn(Lan.g("TableDictatedLines","Words said"),100) { IsWidthDynamic=true,DynamicWeight=1.76f });
				gridLines.NoteSpanStart=1;
				gridLines.NoteSpanStop=6;
				gridLines.ListGridRows.Clear();
				foreach(IChartLine chartLine in _listLines) {
					gridLines.ListGridRows.Add(CreateRow(chartLine));
				}
				gridLines.EndUpdate();
				gridLines.ScrollValue=scroll;
				int index=_listLines.FindIndex(x => x.Key==_keySelected);
				if(index>=0) {
					gridLines.SetSelected(index,true);
				}
				int indexToShow=_listLines.FindIndex(x => x.Key==keyToShow);
				if(indexToShow>=0) {
					gridLines.ScrollToMakeVisible(indexToShow);
				}
			}
			finally {
				_isFilling=false;
			}
			labelEmpty.Visible=_listLines.Count==0;
			int countTicked=_listLines.Count(x => x.IsTicked);
			int countToSee=_listLines.Count(x => !x.IsTicked && x.IsEntry);
			int countNotRead=_listLines.Count(x => x.Role==ChartLineRole.Words);
			int countOrders=_listLines.Count(x => x.Role==ChartLineRole.Order);
			SetText(butAdd,countTicked==0 ? "Add to Chart" : "Add to Chart ("+countTicked+")");
			butAdd.Enabled=countTicked>0;
			butThrowAway.Enabled=_listLines.Count>0;
			//What is charged stands there before anything is pressed.
			string treatment=ObservationTexts.GetTreatment(_listLines);
			labelSummary.ForeColor=UiTheme.GetColor(treatment!="" ? EnumUiColor.Text : EnumUiColor.TextSecondary);
			List<string> listParts=new List<string>();
			if(countOrders>0) {
				listParts.Add(countOrders+" to open");
			}
			if(countToSee>0) {
				listParts.Add(countToSee+" not ticked");
			}
			if(countNotRead>0) {
				listParts.Add(countNotRead+" not read");
			}
			labelSummary.Text=(treatment+" "+string.Join(", ",listParts)).Trim();
			ShowEdits();
		}

		private static GridRow CreateRow(IChartLine chartLine) {
			GridRow row=new GridRow { Tag=chartLine };
			row.Cells.Add(new GridCell(chartLine.IsEntry ? (chartLine.IsTicked ? TextTicked : TextNotTicked) : ""));
			row.Cells.Add(new GridCell(chartLine.PlaceText) { Bold=YN.Yes });
			row.Cells.Add(chartLine.SurfacesText);
			row.Cells.Add(new GridCell(chartLine.KindText) { Bold=chartLine.IsSetComplete ? YN.Yes : YN.Unknown });
			row.Cells.Add(chartLine.CodeText);
			row.Cells.Add(chartLine.DescriptionText);
			row.Cells.Add(new GridCell(chartLine.WordsText) { ColorText=UiTheme.GetColor(EnumUiColor.TextSecondary) });
			row.Note=string.Join("  \u2022  ",new[] { chartLine.EffectText }.Concat(chartLine.ListMarks).Where(x => x!=""));
			if(chartLine.ListMarks.Count>0) {
				row.ColorBackG=UiTheme.GetColor(chartLine.Role==ChartLineRole.Entry || chartLine.Role==ChartLineRole.Order ? EnumUiColor.WarningSubtle : EnumUiColor.SurfaceSubtle);
			}
			return row;
		}

		///<summary>Selects a line, as a click on it does; "" for none.</summary>
		public void SelectLine(string key) {
			if(key==_keySelected) {
				return;
			}
			_keySelected=key;
			int index=_listLines.FindIndex(x => x.Key==key);
			_isFilling=true;
			try {
				gridLines.SetAll(false);
				if(index>=0) {
					gridLines.SetSelected(index,true);
					gridLines.ScrollToMakeVisible(index);
				}
			}
			finally {
				_isFilling=false;
			}
			ShowEdits();
			SelectedLineChanged?.Invoke();
		}

		///<summary>What the line selected can be corrected with, and what it asks.</summary>
		private void ShowEdits() {
			IChartLine? chartLine=LineSelectedNow;
			ChartLineEdits chartLineEdits=chartLine?.Edits??ChartLineEdits.None;
			SetText(butTooth,(chartLineEdits&ChartLineEdits.Teeth)!=0 ? "Teeth" : "Tooth");
			butTooth.Enabled=(chartLineEdits&(ChartLineEdits.Tooth|ChartLineEdits.Teeth))!=0;
			butMore.Enabled=chartLine?.ListChanges.Count>0;
			butSurfaces.Enabled=(chartLineEdits&ChartLineEdits.Surfaces)!=0;
			butCode.Enabled=(chartLineEdits&ChartLineEdits.Code)!=0;
			checkDoneHere.Enabled=(chartLineEdits&ChartLineEdits.DoneHere)!=0;
			checkDoneHere.Checked=chartLine?.IsDoneHere==true;
			butRemove.Enabled=chartLine!=null;
			//Nothing of an order is corrected here: Open stands in the place of the buttons that do.
			bool isOrder=chartLine?.Role==ChartLineRole.Order;
			List<ChartLineChoice> listChoicesAll=chartLine?.ListChoices.ToList()??new List<ChartLineChoice>();
			_choiceMain=isOrder ? listChoicesAll.Find(x => x.IsMain) : null;
			butOpen.Visible=_choiceMain!=null;
			_isEditShown=_choiceMain==null;
			foreach(Control control in new Control[] { butTooth,butSurfaces,butCode,butMore,checkDoneHere }) {
				control.Visible=_isEditShown;
			}
			_listChoices=listChoicesAll.FindAll(x => x!=_choiceMain);
			List<ChartLineChoice> listButtons=_listChoices.FindAll(x => !x.IsCheck);
			_countButtonsChoice=Math.Min(CountChoices,listButtons.Count);
			for(int i=0;i<CountChoices;i++) {
				_arrayButtonsChoice[i].Visible=i<listButtons.Count;
				if(i<listButtons.Count) {
					SetText(_arrayButtonsChoice[i],listButtons[i].Text+(listButtons[i].ListOptions.Count>0 ? " \u25BE" : ""));
				}
			}
			ChartLineChoice? choiceCheck=_listChoices.Find(x => x.IsCheck);
			_hasCheckChoice=choiceCheck!=null;//not read back from Visible, which is false while another tab is shown
			checkChoice.Visible=_hasCheckChoice;
			if(choiceCheck!=null) {
				checkChoice.Text=choiceCheck.Text;
				checkChoice.Checked=choiceCheck.IsChecked;
			}
			Arrange();
		}
		#endregion Show

		#region Clicks
		private void gridLines_CellClick(object? sender,ODGridClickEventArgs e) {
			if(e.Row<0 || e.Row>=_listLines.Count) {
				return;
			}
			LineSelected();
			if(e.Col==0 && _listLines[e.Row].IsEntry) {
				TickClick?.Invoke(_listLines[e.Row]);
			}
		}

		private void LineSelected() {
			if(_isFilling) {
				return;
			}
			int index=gridLines.GetSelectedIndex();
			string key=index<0 || index>=_listLines.Count ? "" : _listLines[index].Key;
			if(key==_keySelected) {
				return;
			}
			_keySelected=key;
			ShowEdits();
			SelectedLineChanged?.Invoke();
		}

		private void Choose(int index) {
			ChartLineChoice? chartLineChoice=_listChoices.FindAll(x => !x.IsCheck).ElementAtOrDefault(index);
			if(chartLineChoice!=null && chartLineChoice.ListOptions.Count>0) {
				ShowOptions(_arrayButtonsChoice[index],chartLineChoice.ListOptions);
				return;
			}
			if(chartLineChoice!=null) {
				ChoiceClick?.Invoke(chartLineChoice);
			}
		}

		private void ChooseCheck() {
			ChartLineChoice? chartLineChoice=_listChoices.Find(x => x.IsCheck);
			if(chartLineChoice!=null) {
				ChoiceClick?.Invoke(chartLineChoice);
			}
		}

		private void DictateClicked() {
			if(_isRecordedOn) {
				StopRecordedClick?.Invoke();
				return;
			}
			List<ToolStripItem> listItems=new List<ToolStripItem>();
			foreach(DictationPlaceKind dictationPlaceKind in DictationListKinds.All) {
				listItems.Add(MakeItem(DictationListKinds.GetName(dictationPlaceKind),() => DictateClick?.Invoke(dictationPlaceKind,false)));
				string procedureSelected=dictationPlaceKind==DictationPlaceKind.Treatment ? FuncProcedureSelected() : "";
				if(procedureSelected!="") {
					listItems.Add(MakeItem("Treatment Done: "+procedureSelected,() => DictateClick?.Invoke(DictationPlaceKind.Treatment,true)));
				}
			}
			ShowMenu(butDictate,listItems);
		}

		private void ShowOptions(Control control,IReadOnlyList<ChartLineChoice> listOptions) {
			if(listOptions.Count>0) {
				ShowMenu(control,listOptions.Select(x => (ToolStripItem)MakeItem(x)).ToList());
			}
		}

		private ToolStripMenuItem MakeItem(ChartLineChoice chartLineChoice) {
			ToolStripMenuItem toolStripMenuItem=MakeItem(chartLineChoice.Text,() => ChoiceClick?.Invoke(chartLineChoice));
			toolStripMenuItem.Checked=chartLineChoice.IsChecked;
			foreach(ChartLineChoice chartLineChoiceOption in chartLineChoice.ListOptions) {
				toolStripMenuItem.DropDownItems.Add(MakeItem(chartLineChoiceOption));
			}
			return toolStripMenuItem;
		}

		private static ToolStripMenuItem MakeItem(string text,Action action) {
			ToolStripMenuItem toolStripMenuItem=new ToolStripMenuItem(text.Replace("&","&&",StringComparison.Ordinal));
			toolStripMenuItem.Click+=(sender,e) => {
				if(toolStripMenuItem.DropDownItems.Count==0) {
					action();
				}
			};
			return toolStripMenuItem;
		}

		///<summary>Under the button. The menu before it is gone by now, or goes: it is disposed here and not when it closes, since its click comes after that.</summary>
		private void ShowMenu(Control control,List<ToolStripItem> listItems) {
			_contextMenuStrip?.Dispose();
			_contextMenuStrip=new ContextMenuStrip { Name="contextMenuDictation" };
			_contextMenuStrip.Items.AddRange(listItems.ToArray());
			if(IsHandleCreated && Visible) {
				_contextMenuStrip.Show(control,new Point(0,control.Height));
			}
		}
		#endregion Clicks

		#region Arrange
		///<summary>How much of the tab's width the window shows. In a small window the Chart's parts reach past its right edge, and Add to Chart must not be there.</summary>
		public void SetWidthShown(int widthShown) {
			if(widthShown!=_widthShown) {
				_widthShown=widthShown;
				Arrange();
			}
		}

		public void Arrange() {
			if(_isArranging || ClientSize.Width<100 || ClientSize.Height<100) {
				return;
			}
			_isArranging=true;
			try {
				using Bitmap bitmap=new Bitmap(1,1);
				using Graphics g=Graphics.FromImage(bitmap);
				Arrange(g);
			}
			finally {
				_isArranging=false;
			}
		}

		private void Arrange(Graphics g) {
			LayoutManagerForms layoutManager=_funcLayoutManager();
			float scale=layoutManager.ScaleF(1);
			int pad=layoutManager.Scale(4);
			int gap=layoutManager.Scale(4);
			int heightButton=layoutManager.Scale(24);
			int left=pad;
			int right=Math.Max(Math.Min(ClientSize.Width,_widthShown),Math.Min(ClientSize.Width,layoutManager.Scale(WidthLeast96)))-pad;
			int y=pad;
			//The first row: start, stop, and who speaks.
			int x=left;
			Place(layoutManager,butVoice,ref x,y,GetWidth(g,ObservationTexts.Stop,scale),heightButton,gap);
			Place(layoutManager,butDictate,ref x,y,GetWidth(g,TextStopRecorded,scale),heightButton,gap);
			Place(layoutManager,butUndo,ref x,y,GetWidth(g,"Undo",scale),heightButton,gap);
			Place(layoutManager,butPause,ref x,y,GetWidth(g,"Resume",scale),heightButton,gap);
			int widthCombo=Math.Min(layoutManager.Scale(110),right-x-gap);
			int widthLabel=GetWidth(g,labelProvider.Text,scale)-layoutManager.Scale(12);
			labelProvider.Visible=right-widthCombo-gap-widthLabel>=x;//at the smallest size the list of providers says enough
			Move(layoutManager,comboProvider,new Rectangle(right-widthCombo,y,widthCombo,layoutManager.Scale(21)));
			Move(layoutManager,labelProvider,new Rectangle(right-widthCombo-gap-widthLabel,y,widthLabel,layoutManager.Scale(21)));
			y+=heightButton+gap;
			if(_view.IsShown) {
				float factor=Math.Max(1,Math.Min(FactorMax,ClientSize.Height/(HeightDesigned*scale)));
				int heightBand=(int)Math.Round(62*scale*factor);
				Move(layoutManager,panelBand,new Rectangle(left,y,right-left,heightBand));
				ArrangeBand(g,layoutManager,scale,factor);
				y+=heightBand+gap;
			}
			//From the bottom: Add to Chart, the corrections, and what the line selected asks.
			int bottom=ClientSize.Height-pad;
			int widthAdd=GetWidth(g,"Add to Chart (99)",scale);
			int widthThrow=GetWidth(g,butThrowAway.Text,scale);
			//What will be charged is never cut: in a narrow tab it takes two lines.
			int widthSummary=right-widthAdd-gap*2-left-widthThrow-gap;
			bool isSummaryTwo=GetWidth(g,labelSummary.Text,scale)-layoutManager.Scale(12)>widthSummary;
			int yAdd=bottom-heightButton-(isSummaryTwo ? layoutManager.Scale(HeightSummaryTwo96-24)/2 : 0);
			Move(layoutManager,butThrowAway,new Rectangle(left,yAdd,widthThrow,heightButton));
			Move(layoutManager,butAdd,new Rectangle(right-widthAdd,yAdd,widthAdd,heightButton));
			int heightSummary=isSummaryTwo ? layoutManager.Scale(HeightSummaryTwo96) : heightButton;
			Move(layoutManager,labelSummary,new Rectangle(left+widthThrow+gap,yAdd+(heightButton-heightSummary)/2,widthSummary,heightSummary));
			int yEdit=yAdd-(isSummaryTwo ? layoutManager.Scale(HeightSummaryTwo96-24)/2 : 0)-gap-heightButton;
			x=left;
			Move(layoutManager,butOpen,new Rectangle(left,yEdit,GetWidth(g,butOpen.Text,scale)+layoutManager.Scale(16),heightButton));
			Place(layoutManager,butTooth,ref x,yEdit,GetWidth(g,butTooth.Text,scale),heightButton,gap);
			Place(layoutManager,butSurfaces,ref x,yEdit,GetWidth(g,butSurfaces.Text,scale),heightButton,gap);
			Place(layoutManager,butCode,ref x,yEdit,GetWidth(g,butCode.Text,scale),heightButton,gap);
			Place(layoutManager,butMore,ref x,yEdit,GetWidth(g,TextMore,scale),heightButton,gap*2);
			Move(layoutManager,checkDoneHere,new Rectangle(x,yEdit+(heightButton-layoutManager.Scale(18))/2,layoutManager.Scale(86),layoutManager.Scale(18)));
			int widthRemove=GetWidth(g,butRemove.Text,scale);
			Move(layoutManager,butRemove,new Rectangle(right-widthRemove,yEdit,widthRemove,heightButton));
			int bottomGrid=yEdit-gap;
			if(_listChoices.Count>0) {
				int yChoice=yEdit-gap-heightButton;
				bottomGrid=yChoice-gap;
				x=left;
				if(_hasCheckChoice) {
					int widthCheck=GetWidth(g,checkChoice.Text,scale)+layoutManager.Scale(8);
					Move(layoutManager,checkChoice,new Rectangle(x,yChoice+(heightButton-layoutManager.Scale(18))/2,widthCheck,layoutManager.Scale(18)));
					x+=widthCheck+gap*2;
				}
				foreach(UI.Button button in _arrayButtonsChoice.Take(_countButtonsChoice)) {
					Place(layoutManager,button,ref x,yChoice,Math.Min(GetWidth(g,button.Text,scale),right-x),heightButton,gap);
				}
			}
			Rectangle rectangleGrid=new Rectangle(left,y,right-left,Math.Max(layoutManager.Scale(40),bottomGrid-y));
			Move(layoutManager,gridLines,rectangleGrid);
			int heightHeader=layoutManager.Scale(24);
			Move(layoutManager,labelEmpty,new Rectangle(rectangleGrid.Left+layoutManager.Scale(8),rectangleGrid.Top+heightHeader,rectangleGrid.Width-layoutManager.Scale(34),
				Math.Max(1,rectangleGrid.Height-heightHeader-layoutManager.Scale(4))));
		}

		private void ArrangeBand(Graphics g,LayoutManagerForms layoutManager,float scale,float factor) {
			_voicePanelTexts.ListTexts.Clear();
			float width=panelBand.ClientSize.Width;
			float left=10*scale;
			float right=width-6*scale;
			float y=2*scale;
			float heightState=17*scale*factor;
			float dot=11*scale*factor;
			_rectangleDot=new RectangleF(left,y+(heightState-dot)/2,dot,dot);
			if(_view.HasClose) {
				int widthClose=GetWidth(g,butCloseBand.Text,scale);
				int heightClose=layoutManager.Scale(24);
				Move(layoutManager,butCloseBand,new Rectangle((int)(right-widthClose),(panelBand.ClientSize.Height-heightClose)/2,widthClose,heightClose));
				right-=widthClose+8*scale;
			}
			float widthLevel=_view.HasLevel ? 56*scale : 0;
			_rectangleLevel=new RectangleF(right-widthLevel,y+(heightState-8*scale)/2,widthLevel,8*scale);
			float rightState=_view.HasLevel ? _rectangleLevel.Left-6*scale : right;
			if(_view.Slow!="") {
				float widthSlow=VoicePanelTexts.Measure(g,_view.Slow,12.5f*scale*factor,true).Width+2*scale;
				_voicePanelTexts.AddLine(g,_view.Slow,new RectangleF(rightState-widthSlow,y,widthSlow,heightState),12.5f*scale*factor,true,EnumUiColor.Danger);
				rightState-=widthSlow+6*scale;
			}
			float leftState=left+dot+6*scale;
			_voicePanelTexts.AddLine(g,_view.State,new RectangleF(leftState,y,rightState-leftState,heightState),12.5f*scale*factor,true,EnumUiColor.Text);
			y+=heightState;
			_voicePanelTexts.AddLine(g,_view.Large,new RectangleF(left,y,right-left,25*scale*factor),19*scale*factor,true,_view.IsAlarm ? EnumUiColor.Danger : EnumUiColor.Text);
			y+=25*scale*factor;
			_voicePanelTexts.AddLine(g,_view.More,new RectangleF(left,y,right-left,17*scale*factor),12.5f*scale*factor,false,EnumUiColor.Text);
		}

		private static void Place(LayoutManagerForms layoutManager,Control control,ref int x,int y,int width,int height,int gap) {
			Move(layoutManager,control,new Rectangle(x,y,width,height));
			x+=width+gap;
		}

		private static void Move(LayoutManagerForms layoutManager,Control control,Rectangle rectangle) {
			if(control.Bounds!=rectangle) {
				layoutManager.Move(control,rectangle);
			}
		}

		private static int GetWidth(Graphics g,string text,float scale) {
			return (int)Math.Ceiling(VoicePanelTexts.Measure(g,text,UiTheme.FontBody.SizeInPoints*96/72*scale,false).Width+16*scale);
		}
		#endregion Arrange

		private void panelBand_Paint(object? sender,PaintEventArgs e) {
			if(!_view.IsShown) {
				return;
			}
			Graphics g=e.Graphics;
			TextRenderingHint textRenderingHintBefore=g.TextRenderingHint;
			System.Drawing.Drawing2D.SmoothingMode smoothingModeBefore=g.SmoothingMode;
			g.TextRenderingHint=TextRenderingHint.ClearTypeGridFit;
			g.FillRectangle(UiTheme.GetBrush(_view.IsAlarm ? EnumUiColor.DangerSubtle : EnumUiColor.SurfaceSubtle),panelBand.ClientRectangle);
			if(_view.IsAlarm) {
				g.FillRectangle(UiTheme.GetBrush(EnumUiColor.Danger),0,0,_funcLayoutManager().ScaleF(4),panelBand.ClientSize.Height);
			}
			g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
			g.FillEllipse(UiTheme.GetBrush(_view.IsListening ? EnumUiColor.Success : EnumUiColor.StrokeStrong),_rectangleDot);
			g.SmoothingMode=smoothingModeBefore;
			if(_view.HasLevel) {
				VoicePanelTexts.DrawLevel(g,_rectangleLevel,_level);
			}
			_voicePanelTexts.Draw(g);
			g.TextRenderingHint=textRenderingHintBefore;
		}
	}
}
