// UI-12 (the layout grid, docs/port-notes/UI-12.md): the grid's rules on the windows of Data\grid-windows.tsv, built off screen at the program's
// font. On the windows the planner lays out (mode "tool"): no two siblings overlap (stacked controls the code switches by Visible excepted), a
// label sits 4 to 8 px before the field it names, nothing covers a group box's title, every check box has its box on the left, controls keep the
// container's padding. Every window of the list (tool and hand): no check box the owner's review named keeps its box on the right. A finding the
// planner itself lists (it reports what it could not place) is in Data\grid-known.tsv with the reason; the test fails on any other, and on a
// known row that no longer happens, so the list only shrinks. The rollout slices add their windows to grid-windows.tsv.
// Round 3 (the owner's addition of 2026-11-21): every rule in every window of the list, the windows laid out by layout scripts too; no text past
// its container's edge; consecutive fields, check boxes and buttons of a column one gap apart.
// UI-EDGE (docs/specs/ui-edge-rule.md): every shown control inside its layout container; a composite control is checked as its own window.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using UiRefreshTests.LayoutSnapshot;
using UiRefreshTests.Scan;
using UiRefreshTests.TextFit;

namespace UiRefreshTests {
	[TestClass]
	public class GridRulesTests {
		///<summary>A grid window: its type's full name and its mode (tool or hand).</summary>
		public class GridWindow {
			public string Window="";
			public string Mode="";
			///<summary>The rollout slice whose grid-windows file holds the row (pilot, 1, 2, ...).</summary>
			public string Slice="";
		}

		public static List<GridWindow> ReadGridWindows() {
			List<GridWindow> listWindows=new List<GridWindow>();
			//UI-12T: one file per slice, Data\grid-windows\<slice>.tsv; the slice column names the file the row is in.
			foreach(SliceLine sliceLine in SliceData.ReadLines(SliceData.Folder("grid-windows"),"window\tslice\tmode\tnote")) {
				string line=sliceLine.Line;
				string[] arrayFields=sliceLine.ArrayFields;
				Assert.AreEqual(4,arrayFields.Length,"grid-windows needs window, slice, mode and note: "+line);
				Assert.AreEqual(sliceLine.Slice,arrayFields[1],"grid-windows: a row is in its slice's file: "+line);
				Assert.IsTrue(arrayFields[2]=="tool" || arrayFields[2]=="hand","grid-windows's mode is tool or hand: "+line);
				listWindows.Add(new GridWindow { Window=arrayFields[0],Mode=arrayFields[2],Slice=arrayFields[1] });
			}
			return listWindows;
		}

		///<summary>The known findings: window, rule, the finding's key, and why.</summary>
		private static HashSet<string> ReadKnown() {
			HashSet<string> hashSetKnown=new HashSet<string>();
			foreach(SliceLine sliceLine in SliceData.ReadLines(SliceData.Folder("grid-known"),"window\trule\tkey\twhy")) {
				string[] arrayFields=sliceLine.ArrayFields;
				hashSetKnown.Add(arrayFields[0]+"\t"+arrayFields[1]+"\t"+arrayFields[2]);
			}
			return hashSetKnown;
		}

		///<summary>UI-12 slice 1 (fix round 8): the texts a window's code gives a label or check box at run time (Data\grid-runtime-texts.tsv:
		///window, control, text with \n for a line break, its width on one line at Segoe UI 9, why), and the words it gives a text box (IsCutInBox). The layout scripts size the control for the
		///widest of its texts (grid_hand.py's Hand.lw); the test sets each text and measures it in the laid-out control.</summary>
		public static List<string[]> ReadRuntimeTexts() {
			List<string[]> listRows=new List<string[]>();
			foreach(SliceLine sliceLine in SliceData.ReadLines(SliceData.Folder("grid-runtime-texts"),"window\tcontrol\ttext\twidth\twhy")) {
				Assert.AreEqual(5,sliceLine.ArrayFields.Length,"grid-runtime-texts needs window, control, text, width and why: "+sliceLine.Line);
				listRows.Add(sliceLine.ArrayFields);
			}
			return listRows;
		}

		///<summary>UI-12 slice 1 (fix round 8): no covered text (the owner's addition of 2026-11-21) in the grid windows, measured as the text-fit
		///scan measures it (TextFitMeasurer at the program's font): every label and check box or radio button the designer shows holds its text,
		///on one line or wrapped in its height (a check box of three lines kept three lines tall: FormFamilyBalancer's Changed Since check box);
		///and every text of grid-runtime-texts.tsv fits the control the code gives it to (FormClinicEdit's Canadian address labels,
		///FormScheduleDayEdit's two-line day).</summary>
		private static void CheckText(GridWindow gridWindow,Control root,List<string[]> listRuntimeTexts,List<string> listFindings) {
			string window=gridWindow.Window;
			foreach(Control control in Walk(root)) {
				if(control==root || !(control is Label || IsCheck(control)) || string.IsNullOrWhiteSpace(control.Text) || control.Width<=0 || control.Height<=0) {
					continue;
				}
				if(control.Dock!=DockStyle.None || !TextFitBoundsRecord.IsDesignedVisible(control) || control.Name=="") {
					continue;
				}
				if(IsCut(control,out string detail)) {
					listFindings.Add(window+"\ttext\t"+control.Name);
					ListTextDetails.Add(window+" "+control.Name+" "+detail);
				}
			}
			foreach(string[] arrayRow in listRuntimeTexts.Where(x => x[0]==window)) {
				Control control=Walk(root).FirstOrDefault(x => x.Name==arrayRow[1]);
				Assert.IsNotNull(control,"grid-runtime-texts.tsv names a control the window does not have: "+string.Join(" ",arrayRow.Take(2)));
				string textDesigner=control.Text;
				try {
					control.Text=arrayRow[2].Replace("\\n","\r\n");
					int width=TextFitMeasurer.MeasureLineGdi(control.Text.Split(new string[] { "\r\n" },StringSplitOptions.None).OrderByDescending(x => x.Length).First(),
						control.Font,TextFitMeasurer.GetStockFlags(control)).Width;
					if(Math.Abs(width-int.Parse(arrayRow[3]))>2 && !control.Text.Contains("\r\n")) {
						listFindings.Add(window+"\truntime-width\t"+control.Name+" measures "+width);
					}
					string detail;
					if(control is TextBox textBox ? IsCutInBox(textBox,out detail) : IsCut(control,out detail)) {
						listFindings.Add(window+"\truntime-text\t"+control.Name);
						ListTextDetails.Add(window+" "+control.Name+" (runtime) "+detail);
					}
				}
				finally {
					control.Text=textDesigner;
				}
			}
		}

		///<summary>The control's text does not fit it. A label as the text-fit scan measures it (TextFitMeasurer): wrapped lines that need more
		///height than it has, or a line 3 px or more too wide or too tall for it (1-2 px is the measure's rounding, the scan's "fixable" class).
		///A check box or radio button: its text wrapped as it draws it (the program's check box: GDI+ in its width less the 12 px box and 3 px;
		///a stock one: TextRenderer in its width less what its preferred size adds to the text, 2 px of rounding allowed as for labels), its line
		///breaks kept; two lines or more that
		///its height does not hold are cut (one line is the grid's 18 and 20 px row, whatever the measure's line spacing). The scan's own
		///classification measures a text with line breaks on one line, so it would read FormFamilyBalancer's three-line check box as too wide
		///rather than too short.</summary>
		private static bool IsCut(Control control,out string detail) {
			if(IsCheck(control)) {
				Size sizeWrapped;
				Size sizeLine;
				if(TextFitMeasurer.IsOfType(control,TextFitMeasurer.TYPE_UI_CHECKBOX)) {
					using(StringFormat stringFormat=new StringFormat()) {
						sizeWrapped=TextFitMeasurer.MeasureWrappedGdiPlus(control.Text,control.Font,control.Width-12-3,stringFormat);
						sizeLine=TextFitMeasurer.MeasureWrappedGdiPlus("Ag",control.Font,1000,stringFormat);
					}
				}
				else {
					TextFormatFlags flags=TextFitMeasurer.GetStockFlags(control);
					int widthExtra=Math.Max(0,control.GetPreferredSize(Size.Empty).Width-TextFitMeasurer.MeasureLineGdi(control.Text,control.Font,flags).Width);
					sizeWrapped=TextFitMeasurer.MeasureWrappedGdi(control.Text,control.Font,control.Width-widthExtra+2,flags);
					sizeLine=TextFitMeasurer.MeasureLineGdi("Ag",control.Font,flags);
				}
				int countLines=(int)Math.Round(sizeWrapped.Height/(double)Math.Max(1,sizeLine.Height));
				detail="wrapped "+sizeWrapped.Width+"x"+sizeWrapped.Height+" ("+countLines+" lines of "+sizeLine.Height+") in "+control.Width+"x"+control.Height
					+" (preferred width "+control.GetPreferredSize(Size.Empty).Width+")";
				return countLines>=2 && sizeWrapped.Height>control.Height+3;
			}
			TextFitResult result=TextFitMeasurer.Measure(control,1f);
			detail=result.Kind+" "+control.Width+"x"+control.Height+" needs +"+result.NeedWidth+" x +"+result.NeedHeight;
			if(result.Method==TextFitMethod.None) {
				return false;
			}
			return result.Kind==TextFitKind.Line || (result.Kind==TextFitKind.Width && (result.NeedWidth>=3 || result.NeedHeight>=3));
		}

		///<summary>What a single-line text box takes of its width beside the text, at 96 dpi, as the gallery's pictures show it: 6 px before the text and 3 after it.  A box that is not on the screen answers with less.</summary>
		private const int TEXTBOX_AROUND=9;

		///<summary>A single-line text box with a text (grid-runtime-texts.tsv) that is wider than its room, at 100% or at 150%: Windows then shows its beginning only (FormMedLabEdit's Gender showed "Fema").  What staff
		///type is of any length, so only the boxes with rows are measured: those the code fills with one of a few words.</summary>
		private static bool IsCutInBox(TextBox textBox,out string detail) {
			detail="";
			foreach(float scale in new float[] { 1f,1.5f }) {
				using(Font font=new Font(textBox.Font.FontFamily,textBox.Font.Size*scale,textBox.Font.Style,textBox.Font.Unit)) {
					int widthText=TextRenderer.MeasureText(TextFitMeasurer.GraphicsMeasure,textBox.Text,font,new Size(int.MaxValue,int.MaxValue),
						TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine).Width;
					int widthNeeded=widthText+(int)Math.Ceiling(TEXTBOX_AROUND*scale);
					if(widthNeeded>(int)(textBox.Width*scale)) {
						detail+="'"+textBox.Text+"' at "+scale.ToString("0%",CultureInfo.InvariantCulture)+" needs "+widthNeeded+" of "+(int)(textBox.Width*scale)+" px. ";
					}
				}
			}
			return detail!="";
		}

		///<summary>The measurements of the text findings, for the failure message.</summary>
		private static List<string> ListTextDetails=new List<string>();

		///<summary>UI-12 slice 1 (fix round 8): outside Canada FormCarrierEdit's Load hides the CDAnet group and the Is CDAnet Carrier check box and
		///sets the window 560 px wide and their heights less tall (this.Height-groupCDAnet.Height-checkIsCDAnet.Height). Every other control, the
		///Carrier Group row Load shows when a CarrierGroupNames definition exists too, stays inside the smaller client area above the bottom bar
		///(the bar is anchored to the bottom and moves up with it).</summary>
		[TestMethod]
		public void FormCarrierEdit_OutsideCanada_EveryControlFits() {
			List<string> listProblems=new List<string>();
			StaRunner.Run(() => {
				NoDatabaseGuard.Install();
				ScanType scanType=WindowBuilder.GetScanTypes().First(x => x.WindowKey=="OpenPmsDental.FormCarrierEdit");
				FitGallery.SetGalleryFont("program");
				try {
					using(BuiltWindow builtWindow=WindowBuilder.Build(scanType)) {
						Control root=((FormODBase)builtWindow.Root).PanelClient;
						Control groupCDAnet=root.Controls["groupCDAnet"];
						Control checkIsCDAnet=root.Controls["checkIsCDAnet"];
						int heightClient=root.Height-groupCDAnet.Height-checkIsCDAnet.Height;
						int widthClient=560-(builtWindow.Form.Width-root.Width);
						Assert.IsTrue(widthClient>500 && widthClient<=560,"The client width at 560 px: "+widthClient);
						//The bottom bar (anchored to the bottom in the designer; LayoutManager keeps it on the client area's bottom).
						List<Control> listBar=new List<Control> { root.Controls["butSave"],root.Controls["butDelete"] };
						Assert.IsTrue(listBar.All(x => x!=null),"Save and Delete stand on the window.");
						int yBar=listBar.Min(x => x.Top)-(root.Height-heightClient);
						foreach(Control control in root.Controls) {
							if(control==groupCDAnet || control==checkIsCDAnet || listBar.Contains(control)) {
								continue;
							}
							if(!TextFitBoundsRecord.IsDesignedVisible(control) && control.Name!="labelCarrierGroupName" && control.Name!="comboCarrierGroupName") {
								continue;
							}
							if(control.Bottom>yBar-UiGrid.PAD || control.Right>widthClient-UiGrid.PAD) {
								listProblems.Add(control.Name+" "+control.Bounds+" (client "+widthClient+" x "+heightClient+", bar at "+yBar+")");
							}
						}
						//Save moves left with the window's right edge (anchored right): it stays right of Delete.
						if(listBar[0].Left-(root.Width-widthClient)<listBar[1].Right+UiGrid.DIALOG_GAP) {
							listProblems.Add("butSave over butDelete");
						}
					}
				}
				finally {
					UiTheme.SetFontForTest(null);
					DefaultFontOverride.Set(TextFitFontOption.Today,1f);
				}
			});
			Assert.AreEqual(0,listProblems.Count,"Controls outside FormCarrierEdit's client area outside Canada: "+string.Join("; ",listProblems));
		}

		///<summary>UI-12 slice 1 fix round 9: the clinic picker draws its label ("Clinic", "Clinics") as a right-aligned WinForms Label draws its
		///text, so in a window where it stands in a column of labels its text ends on the labels' ink edge. Drawn as the gallery draws the window
		///(DesignSheetWindows.Capture), the picker's rightmost ink pixel left of its box is within 1 px of the nearest one of the right-aligned
		///labels whose bounds end where its label area does (6 px before its box). Before this round its paint left out TextBoxControl, so
		///TextRenderer added its side padding and the text ended 3-4 px short of the column (FormPayment 92 against 95-96).</summary>
		[TestMethod]
		public void ClinicPicker_LabelInk_OnTheLabelColumn() {
			string[] arrayWindows=new string[] { "OpenPmsDental.FormPayment","OpenPmsDental.FormAdjust","OpenPmsDental.FormPaySplitEdit","OpenPmsDental.FormRxEdit" };
			List<string> listProblems=new List<string>();
			List<string> listMeasured=new List<string>();
			StaRunner.Run(() => {
				NoDatabaseGuard.Install();
				List<ScanType> listScanTypes=WindowBuilder.GetScanTypes();
				foreach(string window in arrayWindows) {
					ScanType scanType=listScanTypes.First(x => x.WindowKey==window);
					FitGallery.SetGalleryFont("program");
					try {
						using(BuiltWindow builtWindow=WindowBuilder.Build(scanType)) {
							Control root=builtWindow.Root;
							if(root is FormODBase formODBase && formODBase.PanelClient!=null) {
								root=formODBase.PanelClient;
							}
							FitGallery.SettleAfterHandles(builtWindow);
							FitGallery.HideDatePickerCalendars(root);
							List<OpenPmsDental.UI.ComboBoxClinicPicker> listPickers=Walk(root).OfType<OpenPmsDental.UI.ComboBoxClinicPicker>()
								.Where(x => x.ShowLabel && TextFitBoundsRecord.IsDesignedVisible(x)).ToList();
							using(Bitmap bitmap=DesignSheetWindows.Capture(root,Rectangle.Empty)) {
								int countCompared=0;
								foreach(OpenPmsDental.UI.ComboBoxClinicPicker picker in listPickers) {
									int xLabelEnd=picker.Left+picker.WidthLabelArea-(int)Math.Round(UiGrid.LABEL_GAP*picker.DeviceDpi/96f);
									List<Label> listLabels=picker.Parent.Controls.OfType<Label>()
										.Where(x => TextFitBoundsRecord.IsDesignedVisible(x) && x.TextAlign.ToString().EndsWith("Right") && x.RightToLeft!=RightToLeft.Yes
											&& !string.IsNullOrWhiteSpace(x.Text) && Math.Abs(x.Right-xLabelEnd)<=1)
										.ToList();
									if(listLabels.Count==0) {
										continue;
									}
									Point pointPicker=GetOffset(picker,root);
									int inkPicker=GetInkRight(bitmap,new Rectangle(pointPicker.X,pointPicker.Y,picker.WidthLabelArea,picker.Height));
									List<int> listInkLabels=listLabels.Select(x => {
										Point point=GetOffset(x,root);
										return GetInkRight(bitmap,new Rectangle(point.X,point.Y,x.Width,x.Height));
									}).Where(x => x>=0).ToList();
									if(inkPicker<0 || listInkLabels.Count==0) {
										listProblems.Add(window+" "+picker.Name+": no ink found");
										continue;
									}
									countCompared++;
									int diffNearest=listInkLabels.Min(x => Math.Abs(x-inkPicker));
									listMeasured.Add(window+" "+picker.Name+" ink "+inkPicker+", labels "+string.Join(",",listInkLabels));
									if(diffNearest>1) {
										listProblems.Add(window+" "+picker.Name+": its label's ink ends at "+inkPicker+", the column's labels at "+string.Join(",",listInkLabels));
									}
								}
								if(countCompared==0) {
									listProblems.Add(window+": no clinic picker in a column of right-aligned labels");
								}
							}
						}
					}
					finally {
						UiTheme.SetFontForTest(null);
						DefaultFontOverride.Set(TextFitFontOption.Today,1f);
					}
				}
			});
			Assert.AreEqual(0,listProblems.Count,"Clinic pickers whose label is off the label column: "+string.Join("; ",listProblems)
				+Environment.NewLine+"Measured: "+string.Join("; ",listMeasured));
		}

		///<summary>The control's top left in the root's coordinates (the sum of the locations up the parents; group boxes, panels and tab pages
		///have their client area at their bounds' origin).</summary>
		private static Point GetOffset(Control control,Control root) {
			Point point=Point.Empty;
			for(Control controlAt=control;controlAt!=null && controlAt!=root;controlAt=controlAt.Parent) {
				point.Offset(controlAt.Left,controlAt.Top);
			}
			return point;
		}

		///<summary>The rightmost column of the rectangle with a dark (text) pixel, or -1.</summary>
		private static int GetInkRight(Bitmap bitmap,Rectangle rectangle) {
			rectangle.Intersect(new Rectangle(0,0,bitmap.Width,bitmap.Height));
			for(int x=rectangle.Right-1;x>=rectangle.Left;x--) {
				for(int y=rectangle.Top;y<rectangle.Bottom;y++) {
					Color color=bitmap.GetPixel(x,y);
					if(0.299*color.R+0.587*color.G+0.114*color.B<110) {
						return x;
					}
				}
			}
			return -1;
		}

		[TestMethod]
		public void GridWindows_DataFilesAgree() {
			List<GridWindow> listWindows=ReadGridWindows();
			Assert.IsTrue(listWindows.Count>=47,"The pilot's 47 windows are in grid-windows.tsv.");
			HashSet<string> hashSetWindows=new HashSet<string>(listWindows.Select(x => x.Window));
			foreach(SliceLine sliceLine in SliceData.ReadLines(SliceData.Folder("grid-hand"),"designer_file\twindow\tcontrol\tproperty\told\tnew\trule")) {
				string line=sliceLine.Line;
				string[] arrayFields=sliceLine.ArrayFields;
				Assert.AreEqual(7,arrayFields.Length,"grid-hand.tsv: designer file, window, control, property, old, new, rule: "+line);
				Assert.IsTrue(hashSetWindows.Contains(arrayFields[1]),"grid-hand.tsv names a window grid-windows.tsv does not list: "+line);
				Assert.IsTrue(File.Exists(Path.Combine(RepoPaths.Root(),arrayFields[0].Replace('/','\\'))),"grid-hand.tsv's designer file: "+line);
			}
		}

		///<summary>UI-12 fix round: the input frame's choice per text box. A rich text box (ODtextBox) with a border is framed whether it is
		///single-line or multi-line (FormEmailInbox's address and subject boxes, ControlChart's search box); a single-line stock TextBox keeps the
		///one-line rule (framed with a 3-D border, not with a single line); a borderless box and the text inside an up-down box are not.</summary>
		///<summary>UI-12 slice 12: a plain window (a Form that is not a FormODBase) is checked by every rule but the input frame one: its framed
		///text box (a multi-line box with a border) is no finding there, the same box in a program window is one; an overlap is a finding in
		///both.</summary>
		[TestMethod]
		public void PlainWindow_EveryRuleButTheInputFrame() {
			StaRunner.Run(() => {
				using(Form form=new Form { ClientSize=new Size(300,200) })
				using(TextBox textBoxMulti=new TextBox { Name="textNote",Multiline=true,BorderStyle=BorderStyle.FixedSingle,Bounds=new Rectangle(8,8,200,80) })
				using(Button buttonA=new Button { Name="butA",Text="A",Bounds=new Rectangle(8,100,75,24) })
				using(Button buttonB=new Button { Name="butB",Text="B",Bounds=new Rectangle(40,104,75,24) })
				{
					form.Controls.Add(textBoxMulti);
					form.Controls.Add(buttonA);
					form.Controls.Add(buttonB);
					GridWindow gridWindow=new GridWindow { Window="Test.FormPlain",Mode="tool" };
					List<string> listPlain=new List<string>();
					CheckWindow(gridWindow,form,listPlain,isPlain:true);
					List<string> listProgram=new List<string>();
					CheckWindow(gridWindow,form,listProgram,isPlain:false);
					CollectionAssert.DoesNotContain(listPlain,"Test.FormPlain	unframed	textNote","A plain window has no input frame to check.");
					CollectionAssert.Contains(listProgram,"Test.FormPlain	unframed	textNote","A program window's framed text box draws the input frame.");
					CollectionAssert.Contains(listPlain,"Test.FormPlain	overlap	butA butB","Every other rule holds in a plain window.");
					CollectionAssert.Contains(listProgram,"Test.FormPlain	overlap	butA butB");
				}
			});
		}

		///<summary>UI-EDGE (docs/specs/ui-edge-rule.md): a shown control past its layout container's client area is an "edge" finding: a group
		///box past its panel, and past a page of the program's tab control (Edit Claim's Attached Images box past its Attachments page, the
		///owner's report of 2026-12-11). A composite control's own parts (a UserControl inside the window) are its own; a label's text is the
		///frame rule's; a panel that scrolls holds what runs past it.</summary>
		[TestMethod]
		public void EdgeRule_ShownControlPastItsContainer() {
			StaRunner.Run(() => {
				NoDatabaseGuard.Install();
				using(Form form=new Form { ClientSize=new Size(400,300) })
				using(Panel panelMain=new Panel { Name="panelMain",Bounds=new Rectangle(8,8,200,100) })
				using(GroupBox groupImages=new GroupBox { Name="groupImages",Text="Images",Bounds=new Rectangle(8,8,250,50) })
				using(Label labelNote=new Label { Name="labelNote",Text="Note",Bounds=new Rectangle(150,70,120,18) })
				using(UserControl userControlRange=new UserControl { Name="dateRange",Bounds=new Rectangle(8,120,100,24) })
				using(Button butWeek=new Button { Name="butWeek",Text="Week",Bounds=new Rectangle(90,0,40,24) })
				using(Panel panelScroll=new Panel { Name="panelScroll",AutoScroll=true,Bounds=new Rectangle(220,8,100,100) })
				using(ListBox listBoxLong=new ListBox { Name="listLong",IntegralHeight=false,Bounds=new Rectangle(0,0,80,300) })
				using(OpenPmsDental.UI.TabControl tabControl=new OpenPmsDental.UI.TabControl { Name="tabControlAttach",Bounds=new Rectangle(8,150,300,120) })
				using(OpenPmsDental.UI.TabPage tabPage=new OpenPmsDental.UI.TabPage { Name="tabPageAttach",Text="Attachments" })
				using(GroupBox groupAttached=new GroupBox { Name="groupAttached",Text="Attached Images",Bounds=new Rectangle(8,8,400,60) })
				{
					panelMain.Controls.Add(groupImages);
					panelMain.Controls.Add(labelNote);
					userControlRange.Controls.Add(butWeek);
					panelScroll.Controls.Add(listBoxLong);
					tabControl.Controls.Add(tabPage);
					tabPage.Bounds=new Rectangle(2,21,296,97);
					tabPage.Controls.Add(groupAttached);
					form.Controls.Add(panelMain);
					form.Controls.Add(userControlRange);
					form.Controls.Add(panelScroll);
					form.Controls.Add(tabControl);
					List<string> listFindings=new List<string>();
					CheckWindow(new GridWindow { Window="Test.FormEdge",Mode="hand" },form,listFindings,isPlain:true);
					List<string> listEdge=listFindings.Where(x => x.Split('\t')[1]=="edge").ToList();
					CollectionAssert.Contains(listEdge,"Test.FormEdge\tedge\tpanelMain groupImages","A group box past its panel.");
					CollectionAssert.Contains(listEdge,"Test.FormEdge\tedge\ttabPageAttach groupAttached","A group box past its tab page.");
					Assert.AreEqual(2,listEdge.Count,"Only those two: "+string.Join("; ",listEdge));
					List<string> listComposite=new List<string>();
					CheckWindow(new GridWindow { Window="Test.Range",Mode="hand" },userControlRange,listComposite,isPlain:true);
					CollectionAssert.Contains(listComposite,"Test.Range\tedge\tdateRange butWeek","The composite checked as its own window.");
				}
			});
		}

		///<summary>UI-12 slice 12 fix round: a plain window laid out at 150% (BuiltWindow.LayOutAt) has its client size and every child's bounds
		///scaled, as Windows' DPI autoscale does on a 150% screen, so the plain windows can join the 150% galleries; back at 100% it is as
		///built. A program window's kinds are LayoutManager's (not tested here).</summary>
		[TestMethod]
		public void PlainWindow_LayOutAt150_ScalesBounds() {
			StaRunner.Run(() => {
				using(Form form=new Form { ClientSize=new Size(300,200) })
				using(Button button=new Button { Name="butOK",Text="OK",Bounds=new Rectangle(216,168,76,24),Anchor=AnchorStyles.Bottom|AnchorStyles.Right })
				using(Panel panel=new Panel { Name="panelMain",Bounds=new Rectangle(8,8,200,152) })
				{
					form.Controls.Add(button);
					form.Controls.Add(panel);
					BuiltWindow builtWindow=new BuiltWindow { Form=form,Root=form,ScanType=new ScanType { Type=typeof(Form),Kind=BuildKind.PlainWindow } };
					builtWindow.LayOutAt(1.5f);
					Assert.AreEqual(new Size(450,300),form.ClientSize);
					Assert.AreEqual(new Rectangle(324,252,114,36),button.Bounds,"The bottom-right button scaled with the window.");
					Assert.AreEqual(new Rectangle(12,12,300,228),panel.Bounds);
					builtWindow.LayOutAt(1f);
					Assert.AreEqual(new Size(300,200),form.ClientSize);
					Assert.AreEqual(new Rectangle(8,8,200,152),panel.Bounds);
				}
			});
		}

		///<summary>UI-12F: the report designer's PropertyDialog (AutoScaleMode None, in a per-monitor aware exe) scales itself and the property
		///pages it hosts by the screen's dpi once they are added (ScaleToDpi): at 144 dpi its client area and a page's controls are 1.5 times
		///their 96 dpi bounds (at 150% their text was cut: 'Nam', 'Alignm'); at 96 dpi nothing changes. The harness knows its pages
		///(BuiltWindow.IsPropertyDialogPage) and draws them scaled only on a build whose dialog scales them.</summary>
		[TestMethod]
		public void PropertyDialog_ScalesItsPagesByTheDpi() {
			StaRunner.Run(() => {
				NoDatabaseGuard.Install();
				ScanType scanTypePage=WindowBuilder.GetScanTypes().First(x => x.WindowKey=="fyiReporting.RdlDesign.ReportParameterCtl");
				Assert.IsTrue(BuiltWindow.IsPropertyDialogPage(scanTypePage.Type),"ReportParameterCtl is one of PropertyDialog's pages.");
				Assert.IsFalse(BuiltWindow.IsPropertyDialogPage(typeof(UserControl)));
				Assert.IsTrue(BuiltWindow.PropertyDialogScalesPages(scanTypePage.Type.Assembly),"This build's PropertyDialog scales its pages.");
				Type typeDialog=scanTypePage.Type.Assembly.GetType("fyiReporting.RdlDesign.PropertyDialog");
				System.Reflection.MethodInfo methodAddTab=typeDialog.GetMethod("AddTab",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
				System.Reflection.MethodInfo methodScale=typeDialog.GetMethod("ScaleToDpi",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic);
				System.Reflection.FieldInfo fieldPanels=typeDialog.GetField("_TabPanels",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
				foreach(int dpi in new int[] { 96,144 }) {
					using(Form form=(Form)WindowBuilder.CreateBare(typeDialog,typeof(Form)))
					using(UserControl page=(UserControl)WindowBuilder.CreateBare(scanTypePage.Type,typeof(UserControl)))
					{
						fieldPanels.SetValue(form,new List<UserControl>());//a field initializer: CreateBare runs no constructor of the dialog's own
						methodAddTab.Invoke(form,new object[] { "Parameters",page });
						Size sizeClient=form.ClientSize;
						Control controlInPage=page.Controls.Cast<Control>().Where(x => x.Dock==DockStyle.None && x is Button && !x.AutoSize)
							.OrderBy(x => x.Name,StringComparer.Ordinal).First();//a button: its size is its bounds (a text box takes its height from its font)
						Rectangle rectangle=controlInPage.Bounds;
						methodScale.Invoke(null,new object[] { form,dpi });
						float factor=dpi/96f;
						Assert.IsTrue(Math.Abs(form.ClientSize.Width-sizeClient.Width*factor)<=1 && Math.Abs(form.ClientSize.Height-sizeClient.Height*factor)<=1,
							"dpi "+dpi+": the client area "+sizeClient+" -> "+form.ClientSize);
						Assert.IsTrue(Math.Abs(controlInPage.Left-rectangle.Left*factor)<=1 && Math.Abs(controlInPage.Top-rectangle.Top*factor)<=1
							&& Math.Abs(controlInPage.Width-rectangle.Width*factor)<=1 && Math.Abs(controlInPage.Height-rectangle.Height*factor)<=1,
							"dpi "+dpi+": "+controlInPage.Name+" "+rectangle+" -> "+controlInPage.Bounds);
					}
				}
			});
		}

		[TestMethod]
		public void InputFrame_SingleLineODtextBox_IsFramed() {
			StaRunner.Run(() => {
				NoDatabaseGuard.Install();
				using(ODtextBox odTextBoxSingle=new ODtextBox { Multiline=false })
				using(ODtextBox odTextBoxMulti=new ODtextBox { Multiline=true })
				using(ODtextBox odTextBoxBorderless=new ODtextBox { Multiline=false,BorderStyle=BorderStyle.None })
				using(RichTextBox richTextBoxSingle=new RichTextBox { Multiline=false,BorderStyle=BorderStyle.FixedSingle })
				using(TextBox textBox3D=new TextBox { BorderStyle=BorderStyle.Fixed3D })
				using(TextBox textBoxSingleLine=new TextBox { BorderStyle=BorderStyle.FixedSingle })
				using(TextBox textBoxMulti=new TextBox { Multiline=true,BorderStyle=BorderStyle.FixedSingle,Height=80 })
				using(NumericUpDown numericUpDown=new NumericUpDown())
				{
					Assert.AreEqual(BorderStyle.Fixed3D,odTextBoxSingle.BorderStyle,"An ODtextBox's border is the RichTextBox's 3-D one.");
					Assert.IsTrue(CodeBase.UiInputFrame.IsFramed(odTextBoxSingle),"A single-line ODtextBox with a border draws the input frame.");
					Assert.IsTrue(CodeBase.UiInputFrame.IsFramed(odTextBoxMulti),"A multi-line ODtextBox draws the input frame.");
					Assert.IsFalse(CodeBase.UiInputFrame.IsFramed(odTextBoxBorderless),"A borderless ODtextBox has no frame.");
					Assert.IsTrue(CodeBase.UiInputFrame.IsFramed(richTextBoxSingle),"A single-line RichTextBox with a border draws the input frame.");
					Assert.IsTrue(CodeBase.UiInputFrame.IsFramed(textBox3D),"A single-line TextBox with a 3-D border draws the input frame.");
					Assert.IsFalse(CodeBase.UiInputFrame.IsFramed(textBoxSingleLine),"A single-line TextBox with a single line keeps the one-line rule.");
					Assert.IsTrue(CodeBase.UiInputFrame.IsFramed(textBoxMulti),"A multi-line TextBox with a border draws the input frame.");
					Assert.IsTrue(CodeBase.UiInputFrame.IsFramed(numericUpDown),"An up-down box draws the input frame.");
					foreach(Control control in numericUpDown.Controls) {
						Assert.IsFalse(CodeBase.UiInputFrame.IsFramed(control),"The parts of an up-down box have their box's frame.");
					}
				}
			});
		}

		[TestMethod]
		public void GridWindows_FollowTheRules() {
			List<GridWindow> listWindows=ReadGridWindows();
			HashSet<string> hashSetKnown=ReadKnown();
			List<string[]> listRuntimeTexts=ReadRuntimeTexts();
			List<string> listFindings=new List<string>();
			List<string> listFailed=new List<string>();
			//UI-12F: OPMS_UI_GRID_BAR_GAPS names a file for every window's bar gap as this test reads it (window, gap, the control above, the
			//bar's first control, the root's client size): the record of the final consistency pass.
			string pathBarGaps=Environment.GetEnvironmentVariable("OPMS_UI_GRID_BAR_GAPS");
			List<string> listBarGaps=new List<string>();
			StaRunner.Run(() => {
				NoDatabaseGuard.Install();
				List<ScanType> listScanTypes=WindowBuilder.GetScanTypes();
				//UI-12 slice 14: the windows made in their constructor (the message box, the database settings, the imaging windows built in code)
				//are checked as the gallery builds them, with their controls.
				bool isBuildingBefore=WindowBuilder.IsBuildingByConstructor;
				WindowBuilder.IsBuildingByConstructor=true;
				foreach(GridWindow gridWindow in listWindows) {
					ScanType scanType=listScanTypes.FirstOrDefault(x => x.WindowKey==gridWindow.Window);
					if(scanType==null) {
						listFailed.Add(gridWindow.Window+": not a scanned type");
						continue;
					}
					FitGallery.SetGalleryFont("program");
					try {
						using(BuiltWindow builtWindow=WindowBuilder.Build(scanType)) {
							Control root=builtWindow.Root;
							if(root is FormODBase formODBase && formODBase.PanelClient!=null) {
								root=formODBase.PanelClient;
							}
							CheckWindow(gridWindow,root,listFindings,isPlain:IsPlain(scanType) || !(root.FindForm() is FormODBase));//slice 13: the report designer's and ODR's windows are no FormODBase either
							CheckColumns(gridWindow,root,listFindings);
							CheckText(gridWindow,root,listRuntimeTexts,listFindings);
							CheckBarGap(gridWindow,root,GridDump.GetStoredAnchors(builtWindow.LayoutManager),listFindings,listBarGaps);
						}
					}
					catch(Exception exception) {
						listFailed.Add(gridWindow.Window+": "+TierOneScan.Describe(exception));
					}
					finally {
						UiTheme.SetFontForTest(null);
						DefaultFontOverride.Set(TextFitFontOption.Today,1f);
					}
				}
				WindowBuilder.IsBuildingByConstructor=isBuildingBefore;
			});
			if(!string.IsNullOrEmpty(pathBarGaps)) {
				File.WriteAllLines(pathBarGaps,listBarGaps);
			}
			Assert.AreEqual(0,listFailed.Count,"Windows that could not be built: "+string.Join("; ",listFailed));
			List<string> listNew=listFindings.Where(x => !hashSetKnown.Contains(x)).ToList();
			List<string> listGone=hashSetKnown.Where(x => !listFindings.Contains(x)).ToList();
			Assert.AreEqual(0,listNew.Count,"Grid findings not in grid-known.tsv:"+Environment.NewLine+string.Join(Environment.NewLine,listNew)
				+Environment.NewLine+"Text measured:"+Environment.NewLine+string.Join(Environment.NewLine,ListTextDetails));
			Assert.AreEqual(0,listGone.Count,"grid-known.tsv rows that no longer happen (remove them):"+Environment.NewLine+string.Join(Environment.NewLine,listGone));
		}

		///<summary>Adds the window's findings as "window TAB rule TAB key".</summary>
		///<summary>UI-12 slice 12: a plain window, a System.Windows.Forms.Form that is not a FormODBase (the plain exes' windows, the graph's
		///dashboard dialogs) or a UserControl only such a form hosts (the graph's controls). It has no FormODBase frame: no title band of its own
		///(the root is the form's client area, under Windows' title bar) and no input frame (UiInputFrame is attached by FormODBase), so the
		///input frame rule does not apply to it; every other rule does, with the same numbers.</summary>
		public static bool IsPlain(ScanType scanType) {
			return scanType.Kind==BuildKind.PlainWindow || scanType.Kind==BuildKind.UserControlPlain;
		}

		private static void CheckWindow(GridWindow gridWindow,Control root,List<string> listFindings,bool isPlain=false) {
			string window=gridWindow.Window;
			foreach(Control container in Walk(root)) {
				if(container is OpenPmsDental.UI.ODDatePicker || container is OpenPmsDental.UI.ComboBoxClinicPicker) {
					continue;//they lay out their own parts
				}
				List<Control> listKids=container.Controls.Cast<Control>()
					.Where(x => x.Dock==DockStyle.None && TextFitBoundsRecord.IsDesignedVisible(x) && !(container is FlowLayoutPanel) && !(container is TableLayoutPanel))
					.ToList();
				if(container is System.Windows.Forms.TabControl || container is SplitContainer || TextFitMeasurer.IsOfType(container,"OpenPmsDental.UI.TabControl")) {
					continue;
				}
				//Check boxes and radio buttons: the box on the left, in every grid window (the owner's decision of 2026-11-21); right to left
				//(RightToLeft.Yes) puts it on the right too.
				foreach(Control control in listKids) {
					if(control.GetType().GetProperty("CheckAlign",typeof(ContentAlignment)) is System.Reflection.PropertyInfo propertyInfo
						&& ((ContentAlignment)propertyInfo.GetValue(control)==ContentAlignment.MiddleRight || control.RightToLeft==RightToLeft.Yes)
						&& !string.IsNullOrWhiteSpace(control.Text))
					{
						if(gridWindow.Mode=="tool") {
							listFindings.Add(window+"\tcheck-right\t"+control.Name);
						}
					}
				}
				//Round 3: the rules below hold in every grid window, the windows laid out by their layout scripts (mode hand) too; the parts a hand
				//window keeps as on main are in grid-known.tsv with the reason.
				//Siblings that overlap (by their text's extent for labels and check boxes), stacked controls excepted.
				for(int i=0;i<listKids.Count;i++) {
					for(int j=i+1;j<listKids.Count;j++) {
						Rectangle a=GetInk(listKids[i]);
						Rectangle b=GetInk(listKids[j]);
						Rectangle rectangleCross=Rectangle.Intersect(a,b);
						if(rectangleCross.Width<=2 || rectangleCross.Height<=2) {
							continue;
						}
						if(IsStacked(a,b)) {
							continue;
						}
						string[] arrayNames=new string[] { listKids[i].Name,listKids[j].Name }.OrderBy(x => x,StringComparer.Ordinal).ToArray();
						listFindings.Add(window+"\toverlap\t"+arrayNames[0]+" "+arrayNames[1]);
					}
				}
				//A group box's title: nothing starts above the title band's bottom.
				if(!string.IsNullOrEmpty(container.Text) && (container is System.Windows.Forms.GroupBox || TextFitMeasurer.IsOfType(container,"OpenPmsDental.UI.GroupBox"))) {
					int titleBottom=1+TextFitMeasurer.MeasureLineGdiPlus(container.Text,container.Font,StringFormat.GenericDefault).Height;
					foreach(Control control in listKids) {
						if(control.Top<titleBottom-2) {
							listFindings.Add(window+"\ttitle\t"+container.Name+" "+control.Name);
						}
					}
				}
				//A group box's content keeps the padding: nothing runs past its sides or its bottom.
				if(container is System.Windows.Forms.GroupBox || TextFitMeasurer.IsOfType(container,"OpenPmsDental.UI.GroupBox")) {
					foreach(Control control in listKids) {
						Rectangle rectangleInk=GetInk(control);
						if(rectangleInk.Left<4 || rectangleInk.Right>container.Width-4 || control.Bottom>container.Height-2) {
							listFindings.Add(window+"\tpadding\t"+container.Name+" "+control.Name);
						}
					}
				}
				//No text runs past its container's edge (the owner's addition of 2026-11-21: "Text shouldn't be covered by other elements"): a label's
				//or a check box's text extent inside the container's client area. A panel that scrolls holds what runs past its edge.
				if(!(container is ScrollableControl scrollableControl && scrollableControl.AutoScroll)) {
					foreach(Control control in listKids.Where(x => (x is Label || IsCheck(x)) && !string.IsNullOrWhiteSpace(x.Text) && x.Width>0 && x.Height>0)) {
						Rectangle rectangleInk=GetInk(control);
						if(rectangleInk.Left<0 || rectangleInk.Top<0 || rectangleInk.Right>container.ClientSize.Width || rectangleInk.Bottom>container.ClientSize.Height) {
							listFindings.Add(window+"	frame	"+container.Name+" "+control.Name);
						}
					}
				}
				//UI-12 fix round: a control hidden in the designer (the window's code shows it in some setups) stays inside its container's client
				//area too, or it is cut or never seen once shown (FormProcEdit's End time box and Now button past panel1's edge).
				//Layout containers only (the window, panels, group boxes, tab pages, UserControls): a list box's or grid's own hidden scroll bars are
				//theirs to place.
				bool isLayoutContainer=container==root || container is Form || container is UserControl || container is Panel || container is System.Windows.Forms.TabPage
					|| container is System.Windows.Forms.GroupBox || TextFitMeasurer.IsOfType(container,"OpenPmsDental.UI.GroupBox") || TextFitMeasurer.IsOfType(container,"OpenPmsDental.UI.TabPage");
				if(isLayoutContainer && !(container is ScrollableControl scrollableControlHidden && scrollableControlHidden.AutoScroll)) {
					foreach(Control control in container.Controls.Cast<Control>().Where(x => x.Dock==DockStyle.None && !TextFitBoundsRecord.IsDesignedVisible(x)
						&& x.Width>0 && x.Height>0 && x.Name!=""))//an unnamed control is a custom control's own part
					{
						if(control.Left<0 || control.Top<0 || control.Right>container.ClientSize.Width || control.Bottom>container.ClientSize.Height) {
							listFindings.Add(window+"\thidden-frame\t"+container.Name+" "+control.Name);
						}
					}
				}
				//UI-EDGE (docs/specs/ui-edge-rule.md): every shown control inside its layout container's client area too (the owner's report of
				//2026-12-11: Edit Claim's Attached Images group box ran past its 671 px tab page and was cut; the rules above checked only a label's or
				//check box's text and the hidden controls). A composite control (a UserControl inside the window: the date range picker, the code range
				//filter, the time bar) lays out its own parts: its own bounds are checked here, its parts when it is the root, as its own window.
				if(isLayoutContainer && !IsInsideComposite(container,root) && !(container is ScrollableControl scrollableControlShown && scrollableControlShown.AutoScroll)) {
					//A label's or check box's text is the frame rule's (its text's extent, above); a label with a border shows its bounds and stays here.
					foreach(Control control in listKids.Where(x => x.Width>0 && x.Height>0 && x.Name!=""
						&& !(((x is Label labelEdge && labelEdge.BorderStyle==BorderStyle.None) || IsCheck(x)) && !string.IsNullOrWhiteSpace(x.Text))))
					{
						if(control.Left<0 || control.Top<0 || control.Right>container.ClientSize.Width || control.Bottom>container.ClientSize.Height) {
							listFindings.Add(window+"\tedge\t"+container.Name+" "+control.Name);
							ListTextDetails.Add(window+" "+control.Name+" (edge) "+control.Bounds+" in "+container.Name+" "+container.ClientSize);
						}
					}
				}
				//Equal gaps (the owner's addition: "Spacing between items should be the same"): consecutive items of one kind stacked in one column of
				//a container (single-line fields, check boxes and radio buttons, buttons) stand one distance apart; a pair closer than a section gap
				//(12 px) whose gap differs from the container's usual one for that kind by more than 1 px is a finding.
				foreach(Func<Control,bool> funcKind in new Func<Control,bool>[] { IsSingleLineField,IsCheck,IsButton }) {
					List<Control> listOfKind=listKids.Where(funcKind).ToList();
					List<Tuple<Control,Control,int>> listPairs=new List<Tuple<Control,Control,int>>();
					foreach(Control controlA in listOfKind) {
						Control controlB=listOfKind.Where(x => x!=controlA && Math.Abs(x.Left-controlA.Left)<=1 && x.Top>=controlA.Bottom-1 && x.Top-controlA.Bottom<12)
							.OrderBy(x => x.Top).FirstOrDefault();
						if(controlB==null) {
							continue;
						}
						//Not when another control of the container stands between them.
						if(listKids.Any(x => x!=controlA && x!=controlB && x.Top>=controlA.Bottom-1 && x.Bottom<=controlB.Top+1 && x.Right>controlA.Left && x.Left<controlA.Right)) {
							continue;
						}
						listPairs.Add(Tuple.Create(controlA,controlB,controlB.Top-controlA.Bottom));
					}
					if(listPairs.Count<2) {
						continue;
					}
					int gapUsual=listPairs.GroupBy(x => x.Item3).OrderByDescending(x => x.Count()).ThenBy(x => x.Key).First().Key;
					foreach(Tuple<Control,Control,int> tuple in listPairs.Where(x => Math.Abs(x.Item3-gapUsual)>1)) {
						listFindings.Add(window+"	gap	"+tuple.Item1.Name+" "+tuple.Item2.Name);
					}
				}
				//UI-12 fix round: every text box with a border draws the one input frame (the owner's addition, "text also"), the single-line
				//rich text boxes too (FormEmailInbox's address boxes and ControlChart's search box are single-line ODtextBoxes and drew plain
				//white bars). A single-line stock TextBox keeps the one-line rule (framed with a 3-D border), and the text inside an up-down box
				//has its box's frame. In a window the harness builds as a form, the frame is attached too.
				//UI-12 slices 12 and 13: no input frame in a plain window: IsPlain, or (the caller) any window that is no FormODBase (the report
				//designer's dialogs and controls, ODR's): FormODBase's LayoutManager attaches the frame, so those keep the stock text boxes.
				foreach(Control control in listKids.Where(x => !isPlain && x is TextBoxBase && !(x.Parent is UpDownBase) && ((TextBoxBase)x).BorderStyle!=BorderStyle.None)) {
					if(control is TextBox textBox && (!textBox.Multiline || CodeBase.UiInputFrame.IsOneLineTall(textBox)) && textBox.BorderStyle!=BorderStyle.Fixed3D) {
						continue;
					}
					if(!CodeBase.UiInputFrame.IsFramed(control) || (root.FindForm()!=null && !CodeBase.UiInputFrame.IsAttached(control))) {
						listFindings.Add(window+"\tunframed\t"+control.Name);
					}
				}
				//A label right-aligned before a single-line field on its row: 4 to 8 px before it.
				foreach(Control label in listKids.Where(x => x is Label && x.Text!="")) {
					if(!(label is Label labelStock) || (labelStock.TextAlign!=ContentAlignment.MiddleRight && labelStock.TextAlign!=ContentAlignment.TopRight)) {
						continue;
					}
					Control field=listKids.Where(x => IsSingleLineField(x) && Math.Abs(CenterY(x)-CenterY(label))<=4 && x.Left>=label.Right-8 && x.Left-label.Right<=40)
						.OrderBy(x => x.Left).FirstOrDefault();
					if(field==null) {
						continue;
					}
					int gap=field.Left-label.Right;
					if(gap<4 || gap>8) {
						listFindings.Add(window+"\tlabel-gap\t"+label.Name+" "+field.Name);
					}
					//UI-12 slice 9 fix round: the label's text is centred on its field (the vertical centres within 1 px). The planner centred
					//FormTaskListEdit's Date box on the two-line note beside it and left the label 4 px higher, its text over the box's centre.
					//UI-12F (the final consistency pass): in every slice, the pilot's and slices 1 to 8's too (their 15 labels fixed).
					if(Math.Abs(CenterY(field)-CenterY(label))>1) {
						listFindings.Add(window+"\tlabel-centre\t"+label.Name+" "+field.Name);
					}
				}
				//UI-12 slice 1 (fix round 8): a clinic picker under a field of a column (the next row, its box within 40 px of the field's left edge)
				//has its box on that column: the same left edge, and under a combo box of about its width (right edges within 16 px, the grid's edge
				//snap) the same right edge too (FormRpDPPOvercharged's and FormRpProcOverpaid's Clinics under Providers). A picker that ends on the
				//picker button after the combo box (FormAdjust) or well past it is a wider field on the column. The column check does not see a
				//picker: it names itself, no label stands before it.
				foreach(Control picker in listKids.Where(x => x is OpenPmsDental.UI.ComboBoxClinicPicker comboBoxClinicPicker && comboBoxClinicPicker.ShowLabel)) {
					Rectangle rectangleBox=GetBox(picker);
					Control fieldAbove=listKids.Where(x => x!=picker && IsSingleLineField(x) && x.Bottom<=picker.Top+1 && picker.Top-x.Bottom<12
						&& Math.Abs(GetBox(x).Left-rectangleBox.Left)<=40).OrderByDescending(x => x.Bottom).FirstOrDefault();
					if(fieldAbove==null) {
						continue;
					}
					Rectangle rectangleAbove=GetBox(fieldAbove);
					bool isComboAbove=fieldAbove is System.Windows.Forms.ComboBox || fieldAbove.GetType().Name.Contains("ComboBox");
					if(Math.Abs(rectangleAbove.Left-rectangleBox.Left)>1
						|| (isComboAbove && Math.Abs(rectangleAbove.Right-rectangleBox.Right)<=16 && Math.Abs(rectangleAbove.Right-rectangleBox.Right)>1))
					{
						listFindings.Add(window+"\tpicker-column\t"+picker.Name+" "+fieldAbove.Name);
					}
				}
			}
		}

		///<summary>UI-12F (the final consistency pass): the window's bottom bar stands a section gap (12 px, UI-12.md section 1) or more under
		///the content above it; many scripts put it 8 px under (the sibling gap). More is allowed: a window that keeps main's size shares the
		///room it does not fill out as equal gaps, the one over the bar too. The anchors are the designer's as the window's LayoutManager
		///stores them (it leaves every control at Top|Left: GridDump.GetStoredAnchors); a window without one keeps its controls' own.</summary>
		private static void CheckBarGap(GridWindow gridWindow,Control root,Dictionary<Control,AnchorStyles> dictAnchors,List<string> listFindings,List<string> listBarGaps) {
			List<Control> listKids=root.Controls.Cast<Control>().Where(x => x.Dock==DockStyle.None && TextFitBoundsRecord.IsDesignedVisible(x)).ToList();
			Func<Control,AnchorStyles> funcAnchor=x => dictAnchors.TryGetValue(x,out AnchorStyles anchorStyles) ? anchorStyles : x.Anchor;
			int? gapBar=GetBarGap(listKids,funcAnchor,out Control controlAbove,out Control controlBar);
			listBarGaps.Add(gridWindow.Window+"\t"+gapBar+"\t"+controlAbove?.Name+" "+controlAbove?.Bounds+"\t"+controlBar?.Name+" "+controlBar?.Bounds+"\t"+root.ClientSize);
			if(gapBar is int gap && gap<UiGrid.SECTION_GAP) {
				listFindings.Add(gridWindow.Window+"\tbar-gap\t"+controlAbove.Name+" "+controlBar.Name);
				ListTextDetails.Add(gridWindow.Window+" bar gap "+gap+" px between "+controlAbove.Name+" and "+controlBar.Name);
			}
		}

		///<summary>UI-12F: the gap between the window's bottom bar and the lowest control above it, null when the window has no bar. The bar is
		///the row of the lowest buttons anchored to the bottom and not the top (or named OK, Save, Cancel or Close), the buttons and
		///bottom-anchored controls that start on that row (a Delete button, a note or check box beside the buttons) and a caption over one of
		///them; a row it shares with other controls is no bottom bar. grid_hand.bar_section_gap reads it the same way. The
		///content is every other control that ends above the bar's top (a list beside the bar, down to the window's bottom, is no content
		///above it).</summary>
		public static int? GetBarGap(List<Control> listKids,Func<Control,AnchorStyles> funcAnchor,out Control controlAbove,out Control controlBar) {
			controlAbove=null;
			controlBar=null;
			string[] arrayDialogNames=new string[] { "butOK","butSave","butCancel","butClose" };
			List<Control> listButtons=listKids.Where(x => IsAnyButton(x) && ((funcAnchor(x) & (AnchorStyles.Top|AnchorStyles.Bottom))==AnchorStyles.Bottom
				|| arrayDialogNames.Contains(x.Name))).ToList();
			if(listButtons.Count==0) {
				return null;
			}
			Control controlLowest=listButtons.OrderByDescending(x => x.Bottom).First();
			List<Control> listRow=listButtons.Where(x => Math.Min(x.Bottom,controlLowest.Bottom)-Math.Max(x.Top,controlLowest.Top)>4).ToList();
			int yRow=listRow.Min(x => x.Top);
			List<Control> listBar=listKids.Where(x => listRow.Contains(x) || (x.Top>=yRow-4 && listRow.Any(y => Math.Min(x.Bottom,y.Bottom)-Math.Max(x.Top,y.Top)>4)
				&& (IsAnyButton(x) || (funcAnchor(x) & (AnchorStyles.Top|AnchorStyles.Bottom))==AnchorStyles.Bottom))).ToList();
			//The bottom-anchored rows of labels, fields and check boxes stacked on the bar (8 px or less over it: FormConfirmationSetup's two status
			//rows; a second row of bar buttons on the first's columns: FormRpTreatmentFinder) are one bottom block with it; another button or a
			//list over the bar is content (FormReconcileAllergy's Remove Selected).
			while(true) {
				int yTop=listBar.Min(x => x.Top);
				List<Control> listMore=listKids.Where(x => !listBar.Contains(x) && (funcAnchor(x) & (AnchorStyles.Top|AnchorStyles.Bottom))==AnchorStyles.Bottom
					&& x.Height<=30 && (!IsAnyButton(x) || listBar.Any(y => IsAnyButton(y) && (Math.Abs(y.Left-x.Left)<=1 || Math.Abs(y.Right-x.Right)<=1)))
					&& yTop-x.Bottom>=0 && yTop-x.Bottom<=UiGrid.SIBLING_GAP).ToList();
				if(listMore.Count==0) {
					break;
				}
				listBar.AddRange(listMore);
			}
			//A row the bar shares with other controls (FormDisplayFieldEdit's Column Width row with Save beside it, a list or group beside a column
			//of buttons that ends at the window's bottom: FormCounties, FormRpOutstandingIns) is no bottom bar.
			if(listKids.Any(x => !listBar.Contains(x) && listBar.Any(y => Math.Min(x.Bottom,y.Bottom)-Math.Max(x.Top,y.Top)>4))) {
				return null;
			}
			//A caption over a bar control (a label ending 0 to 4 px over it, beside it: FormClaimPayTotal's "On all unpaid amounts:" over
			//Write-off) belongs to the bar: the gap is the one over the caption.
			listBar.AddRange(listKids.Where(x => x is Label && !listBar.Contains(x) && listBar.Any(y => IsAnyButton(y) && y.Top-x.Bottom>=0 && y.Top-x.Bottom<=4
				&& Math.Min(x.Right,y.Right)-Math.Max(x.Left,y.Left)>0)).ToList());
			int yBar=listBar.Min(x => x.Top);
			controlBar=listBar.OrderBy(x => x.Top).ThenBy(x => x.Left).First();
			controlAbove=listKids.Where(x => !listBar.Contains(x) && x.Width>0 && x.Height>0 && x.Bottom<=yBar)
				.OrderByDescending(x => x.Bottom).ThenBy(x => x.Name,StringComparer.Ordinal).FirstOrDefault();
			if(controlAbove==null) {
				return null;
			}
			return yBar-controlAbove.Bottom;
		}

		private static bool IsAnyButton(Control control) {
			return control is System.Windows.Forms.Button || control.GetType().FullName=="OpenPmsDental.UI.Button";
		}

		///<summary>UI-12F (the final consistency pass; the lead's decision at slice 6, "a window never shrinks"): every designer file a slice owns
		///(the grid windows' and the user controls laid out with them) is at least main's size before UI-12 (Data\grid-main-sizes.tsv: the window's
		///or user control's ClientSize or Size in the layout snapshot of 79d92c89b, the last main before the pilot merged), in both directions.
		///A window whose code sets its width or height (code_sized) is held to the other direction only. The sizes are read from the designer
		///files as the layout snapshot reads them.</summary>
		[TestMethod]
		public void GridWindows_NeverShrink() {
			Dictionary<string,string[]> dictMain=new Dictionary<string,string[]>();
			foreach(string line in File.ReadAllLines(Path.Combine(RepoPaths.Root(),"tests","UiRefreshTests","Data","grid-main-sizes.tsv"))) {
				if(line=="" || line.StartsWith("#") || line.StartsWith("file\t")) {
					continue;
				}
				string[] arrayFields=line.Split('\t');
				Assert.AreEqual(4,arrayFields.Length,"grid-main-sizes.tsv needs file, size, code_sized and why: "+line);
				Assert.IsTrue(arrayFields[2]=="" || arrayFields[2]=="width" || arrayFields[2]=="height","code_sized is empty, width or height: "+line);
				Assert.AreEqual(arrayFields[2]=="",arrayFields[3]=="","A code-sized row says why, and only such a row: "+line);
				dictMain[arrayFields[0]]=arrayFields;
			}
			SliceData.SnapshotOwners snapshotOwners=SliceData.SnapshotOwners.FromData();
			List<string> listProblems=new List<string>();
			int countChecked=0;
			foreach(LayoutSnapshotRow row in LayoutSnapshotBuilder.Build(RepoPaths.Root()).Where(x => x.Control==".")) {
				if(snapshotOwners.Owner(row.File)==SliceData.UNSLICED || !dictMain.TryGetValue(row.File,out string[] arrayMain)) {
					continue;
				}
				string sizeNow=row.ClientSize!="" ? row.ClientSize : row.Size;
				int[] arrayNow=sizeNow.Split(',').Select(int.Parse).ToArray();
				int[] arrayWas=arrayMain[1].Split(',').Select(int.Parse).ToArray();
				countChecked++;
				if((arrayNow[0]<arrayWas[0] && arrayMain[2]!="width") || (arrayNow[1]<arrayWas[1] && arrayMain[2]!="height")) {
					listProblems.Add(row.File+" "+sizeNow+" (main "+arrayMain[1]+")");
				}
			}
			Assert.IsTrue(countChecked>=900,"The grid windows' designer files: "+countChecked);
			foreach(string[] arrayMain in dictMain.Values.Where(x => x[2]!="")) {
				Assert.AreNotEqual(SliceData.UNSLICED,snapshotOwners.Owner(arrayMain[0]),"A code-sized row is a grid window's: "+arrayMain[0]);
			}
			Assert.AreEqual(0,listProblems.Count,"Grid windows smaller than on main before UI-12 (a window never shrinks):"+Environment.NewLine
				+string.Join(Environment.NewLine,listProblems));
		}

		///<summary>Fields named by a label on their row share one left edge with the fields of other rows, group boxes and tab pages whose left edge
		///is within 40 px of theirs (window coordinates): the grid's field columns. A Preferences page has one field column.</summary>
		private static void CheckColumns(GridWindow gridWindow,Control root,List<string> listFindings) {
			List<Tuple<string,int>> listFields=new List<Tuple<string,int>>();
			//Round 3: the tab pages a field stands in (their names from the window down). Fields of two tab pages of one tab control are never on
			//screen together, so they need not share a column: a field is compared with the fields of its own page and of the pages around it.
			Dictionary<string,string> dictionaryPages=new Dictionary<string,string>();
			foreach(Control container in Walk(root)) {
				if(container is FlowLayoutPanel || container is TableLayoutPanel || container is SplitContainer) {
					continue;
				}
				List<Control> listKids=container.Controls.Cast<Control>().Where(x => x.Dock==DockStyle.None && TextFitBoundsRecord.IsDesignedVisible(x)).ToList();
				foreach(Control label in listKids.Where(x => x is Label && !string.IsNullOrWhiteSpace(x.Text))) {
					Control field=listKids.Where(x => IsSingleLineField(x) && Math.Abs(CenterY(x)-CenterY(label))<=4 && GetBox(x).Left>=label.Right-8
						&& GetBox(x).Left-label.Right<=40).OrderBy(x => GetBox(x).Left).FirstOrDefault();
					if(field==null) {
						continue;
					}
					//The x in the window: the control's Left and its containers' (the designer's coordinates, as the planner sums them).
					int x=GetBox(field).Left;
					for(Control controlUp=container;controlUp!=null && controlUp!=root;controlUp=controlUp.Parent) {
						x+=controlUp.Left;
					}
					listFields.Add(Tuple.Create(field.Name,x));
					string pages="";
					for(Control controlUp=container;controlUp!=null && controlUp!=root;controlUp=controlUp.Parent) {
						if(controlUp is System.Windows.Forms.TabPage || TextFitMeasurer.IsOfType(controlUp,"OpenPmsDental.UI.TabPage")) {
							pages="/"+controlUp.Name+pages;
						}
					}
					dictionaryPages[field.Name]=pages;
				}
			}
			bool isPreferencesPage=gridWindow.Window.Substring(gridWindow.Window.LastIndexOf('.')+1).StartsWith("UserControl");
			if(isPreferencesPage && listFields.Count>1) {
				int xPage=listFields.GroupBy(x => x.Item2).OrderByDescending(x => x.Count()).ThenByDescending(x => x.Key).First().Key;
				foreach(Tuple<string,int> tuple in listFields.Where(x => Math.Abs(x.Item2-xPage)>1)) {//1 px: rounding of nested group boxes
					listFindings.Add(gridWindow.Window+"	column	"+tuple.Item1);
				}
				return;
			}
			HashSet<string> hashSetFound=new HashSet<string>();
			foreach(string pagesContext in dictionaryPages.Values.Distinct()) {
				//The fields on screen with this page: its own and those of the pages around it (a prefix of its path).
				List<Tuple<string,int>> listSorted=listFields.Where(x => (pagesContext+"/").StartsWith(dictionaryPages[x.Item1]+"/"))
					.OrderBy(x => x.Item2).ToList();
				int i=0;
				while(i<listSorted.Count) {
					List<Tuple<string,int>> listCluster=listSorted.Skip(i).TakeWhile(x => x.Item2-listSorted[i].Item2<=40).ToList();
					int xMax=listCluster.Max(x => x.Item2);
					foreach(Tuple<string,int> tuple in listCluster.Where(x => xMax-x.Item2>1)) {
						if(hashSetFound.Add(tuple.Item1)) {
							listFindings.Add(gridWindow.Window+"	column	"+tuple.Item1);
						}
					}
					i+=listCluster.Count;
				}
			}
		}

		private static IEnumerable<Control> Walk(Control control) {
			yield return control;
			//The date picker and the clinic picker lay out their own parts.
			if(control is OpenPmsDental.UI.ODDatePicker || control is OpenPmsDental.UI.ComboBoxClinicPicker) {
				yield break;
			}
			foreach(Control child in control.Controls) {
				foreach(Control control2 in Walk(child)) {
					yield return control2;
				}
			}
		}

		///<summary>UI-EDGE: the container is a composite control below the root, or one of its parts: a UserControl (or a date or clinic picker)
		///between the container, itself included, and the root. Such a control places its own parts; the grid windows list it as its own window.
		///The program's tab control and split container are UserControls too, but their pages and panels hold the window's own controls: they
		///are layout containers of the window.</summary>
		private static bool IsInsideComposite(Control container,Control root) {
			for(Control control=container;control!=null && control!=root;control=control.Parent) {
				if(control is OpenPmsDental.UI.TabControl || control is OpenPmsDental.UI.SplitContainer) {
					continue;
				}
				if(control is UserControl || control is OpenPmsDental.UI.ODDatePicker || control is OpenPmsDental.UI.ComboBoxClinicPicker) {
					return true;
				}
			}
			return false;
		}

		private static int CenterY(Control control) {
			return control.Top+control.Height/2;
		}

		private static bool IsSingleLineField(Control control) {
			string name=control.GetType().Name;
			if(control is TextBoxBase textBoxBase && textBoxBase.Multiline) {
				return false;
			}
			return control.Height<=30 && (control is TextBoxBase || control is System.Windows.Forms.ComboBox || control is DateTimePicker || control is UpDownBase
				|| name.Contains("ComboBox") || name.Contains("DatePicker"));
		}

		private static bool IsCheck(Control control) {
			return control is RadioButton || control is System.Windows.Forms.CheckBox || TextFitMeasurer.IsOfType(control,TextFitMeasurer.TYPE_UI_CHECKBOX);
		}

		private static bool IsButton(Control control) {
			return (control is System.Windows.Forms.Button || control.GetType().FullName=="OpenPmsDental.UI.Button") && control.Height<=30;
		}

		///<summary>Stacked on (nearly) the same bounds: controls the code switches by Visible.</summary>
		private static bool IsStacked(Rectangle a,Rectangle b) {
			Rectangle rectangleCross=Rectangle.Intersect(a,b);
			long areaSmall=Math.Min((long)a.Width*a.Height,(long)b.Width*b.Height);
			long areaLarge=Math.Max((long)a.Width*a.Height,(long)b.Width*b.Height);
			//Controls switched at run time stand on about the same bounds; a small box inside a large list is an overlap (round 2: the Age box in
			//FormPatientEdit's Family Relationships list passed as stacked).
			return areaSmall>0 && (long)rectangleCross.Width*rectangleCross.Height>=0.6*areaSmall && areaSmall>=0.4*areaLarge;
		}

		///<summary>The input box a field column aligns: a clinic picker's box after its label area; otherwise the ink.</summary>
		private static Rectangle GetBox(Control control) {
			if(control is OpenPmsDental.UI.ComboBoxClinicPicker comboBoxClinicPicker && comboBoxClinicPicker.ShowLabel) {
				int widthLabel=comboBoxClinicPicker.WidthLabelArea;
				return new Rectangle(control.Left+widthLabel,control.Top,control.Width-widthLabel,control.Height);
			}
			return GetInk(control);
		}

		///<summary>The part of the bounds the control draws in: a label's or check box's text extent on the side it is aligned to.</summary>
		private static Rectangle GetInk(Control control) {
			Rectangle rectangle=control.Bounds;
			//A date picker's box sits inside its bounds (its own layout); a clinic picker draws its own label before its box.
			if(control is OpenPmsDental.UI.ODDatePicker odDatePicker && odDatePicker.Controls.Find("textDate",false).FirstOrDefault() is Control controlDate) {
				return new Rectangle(rectangle.X+controlDate.Left,rectangle.Y,controlDate.Width,rectangle.Height);
			}
			if(control is OpenPmsDental.UI.ComboBoxClinicPicker comboBoxClinicPicker && comboBoxClinicPicker.ShowLabel) {
				//Fix round: its box and its own label, which it draws right-aligned 6 px before the box (another control over the label covers it); slice 1:
				//its label area is sized from the text (WidthLabelArea).
				int widthLabel=comboBoxClinicPicker.WidthLabelArea;
				int widthText;
				using(StringFormat stringFormat=new StringFormat(StringFormat.GenericTypographic)) {
					widthText=TextFitMeasurer.MeasureLineGdiPlus(comboBoxClinicPicker.IsMultiSelect ? "Clinics" : "Clinic",comboBoxClinicPicker.Font,stringFormat).Width;
				}
				int xText=Math.Max(0,widthLabel-(int)Math.Round(UiGrid.LABEL_GAP*comboBoxClinicPicker.DeviceDpi/96f)-widthText);
				return new Rectangle(rectangle.X+xText,rectangle.Y,rectangle.Width-xText,rectangle.Height);
			}
			if(string.IsNullOrWhiteSpace(control.Text)) {
				return rectangle;
			}
			if(control is Label label) {
				int width=TextFitMeasurer.MeasureLineGdi(label.Text,label.Font,TextFitMeasurer.GetStockFlags(label)).Width+4;
				if(width>=rectangle.Width) {
					return rectangle;
				}
				string align=label.TextAlign.ToString();
				if(align.EndsWith("Right")) {
					return new Rectangle(rectangle.Right-width,rectangle.Y,width,rectangle.Height);
				}
				if(align.EndsWith("Center")) {
					return new Rectangle(rectangle.X+(rectangle.Width-width)/2,rectangle.Y,width,rectangle.Height);
				}
				return new Rectangle(rectangle.X,rectangle.Y,width,rectangle.Height);
			}
			if(TextFitMeasurer.IsOfType(control,TextFitMeasurer.TYPE_UI_CHECKBOX)) {
				using(StringFormat stringFormat=new StringFormat(StringFormat.GenericDefault)) {
					int width=16+TextFitMeasurer.MeasureLineGdiPlus(control.Text,control.Font,stringFormat).Width+2;
					if(width<rectangle.Width) {
						return new Rectangle(rectangle.X,rectangle.Y,width,rectangle.Height);
					}
				}
			}
			return rectangle;
		}
	}
}
