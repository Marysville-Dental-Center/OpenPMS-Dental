// What can be pressed in a window (docs/specs/complete-run.md): buttons, tool bars, menus, tabs and the first row of a grid, of Windows Forms and of WPF. Finding and pressing are on the window's thread.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using System.Windows.Forms.Integration;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using WindowChecksTests.InProc;

namespace ApiTrialTests.Windows {
	///<summary>In the order in which a window's are pressed: a tab shows others, and a save closes the window.</summary>
	public enum ClickKind {
		Button,
		Row,
		Tab,
		Save,
	}

	public sealed class Clickable {
		///<summary>The same in every process: the control's name, or its text where it has none.</summary>
		public string Key="";
		public string Text="";
		public ClickKind Kind;
		public Action Press=() => { };
		///<summary>Of a new row: chooses it only.</summary>
		public Action Select=() => { };

		public override string ToString() {
			return Key+(Text=="" || Key.EndsWith(Text,StringComparison.Ordinal) ? "" : " \""+Text+"\"");
		}
	}

	///<summary>A line of notpressed.tsv: nothing of it is done in a run, and the result says so. "-" as the reason: it is pressed, whatever the lines after it say.</summary>
	public sealed class NotPressed {
		private readonly Regex _regexWindow;
		private readonly Regex _regexWhat;
		public string Why { get; }

		public NotPressed(string window,string what,string why) {
			_regexWindow=new Regex("^(?:"+window+")$",RegexOptions.CultureInvariant);
			_regexWhat=new Regex(what,RegexOptions.CultureInvariant|RegexOptions.IgnoreCase);
			Why=why;
		}

		public static List<NotPressed> ReadFile(string path) {
			return Tsv.Read(path,3).Select(x => new NotPressed(x[0],x[1],x[2])).ToList();
		}

		///<summary>"" for what may be pressed.</summary>
		public static string GetWhy(IEnumerable<NotPressed> notPressed,string window,Clickable clickable) {
			string why=notPressed.FirstOrDefault(x => x._regexWindow.IsMatch(window) && (x._regexWhat.IsMatch(clickable.Key) || x._regexWhat.IsMatch(clickable.Text)))?.Why??"";
			return why=="-" ? "" : why;
		}
	}

	public static class Clickables {
		///<summary>The schedule goes to this day when the one it shows has no appointment. 0 for none.</summary>
		public static long AptNum;
		public static DateTime AptDate;
		///<summary>A view of the schedule that shows its operatory.</summary>
		public static long ApptViewNum;
		///<summary>Of everyrow.tsv: the window, and the key of a grid or list whose rows are pressed one by one.</summary>
		public static List<(Regex window,Regex key)> EveryRow=new List<(Regex window,Regex key)>();
		private const int MAX_ROWS=250;
		private static string _window="";

		private static bool IsEveryRow(string key) {
			return EveryRow.Any(x => x.window.IsMatch(_window) && x.key.IsMatch(key));
		}
		private static readonly Regex _regexSave=new Regex(@"^(ok|save|save and close|but(ok|save|saveclose))$",RegexOptions.CultureInvariant|RegexOptions.IgnoreCase);
		private static readonly Regex _regexChangesAppointment=new Regex(@"^(Send to Unscheduled List|Break Appointment|Mark as ASAP|Set Complete|Cut Blockout|Paste Blockout)$",RegexOptions.CultureInvariant);
		private static readonly Regex _regexClose=new Regex(@"^(cancel|close|exit|but(cancel|close|exit))$",RegexOptions.CultureInvariant|RegexOptions.IgnoreCase);

		///<summary>Those that are shown and on now. The buttons that only close the window are left out: the run closes it itself.</summary>
		public static List<Clickable> Find(Control root) {
			List<Clickable> listClickables=new List<Clickable>();
			_window=root.GetType().Name;
			Walk(root,"",listClickables);
			listClickables.RemoveAll(x => x.Kind==ClickKind.Button && (_regexClose.IsMatch(x.Key.Split('/').Last()) || _regexClose.IsMatch(x.Text)));
			Dictionary<string,int> dictCounts=new Dictionary<string,int>(StringComparer.Ordinal);
			foreach(Clickable clickable in listClickables) {
				dictCounts.TryGetValue(clickable.Key,out int count);
				dictCounts[clickable.Key]=count+1;
				if(count>0) {
					clickable.Key+="#"+(count+1);
				}
			}
			return listClickables;
		}

		private static string Clean(object? text) {
			return Regex.Replace((text?.ToString()??"").Replace("&",""),@"\s+"," ").Trim().TrimEnd('.');
		}

		private static string Join(string prefix,string name) {
			return prefix=="" ? name : prefix+"/"+name;
		}

		private static void Add(List<Clickable> listClickables,string prefix,string name,object? text,ClickKind clickKind,Action press) {
			string textClean=Clean(text);
			string key=Join(prefix,name=="" ? textClean : name);
			if(clickKind==ClickKind.Button && (_regexSave.IsMatch(name) || _regexSave.IsMatch(textClean))) {
				clickKind=ClickKind.Save;
			}
			if(name!="" || textClean!="") {
				listClickables.Add(new Clickable { Key=key,Text=textClean,Kind=clickKind,Press=press });
			}
		}

		///<summary>As staff do when a window says that something has to be chosen first: the first row of each grid and list that is shown and has nothing chosen. isTwo: the second row too. False when there was nothing to
		///choose.</summary>
		public static bool ChooseFirst(Control root,bool isTwo=false) {
			bool isChosen=false;
			foreach(Control control in Ui.AllControls(root).Where(x => x.Visible && x.Enabled).ToList()) {
				if(control is GridOD gridOD && gridOD.ListGridRows.Count>0 && gridOD.SelectionMode!=OpenPmsDental.UI.GridSelectionMode.None && gridOD.GetSelectedIndex()==-1) {
					int y=Enumerable.Range(0,gridOD.Height).FirstOrDefault(x => gridOD.PointToRow(x)==0);
					Ui.Call(gridOD,"OnMouseDown",new MouseEventArgs(MouseButtons.Left,1,10,y,0));//some windows note the choice when a row is clicked
					Ui.Call(gridOD,"OnMouseUp",new MouseEventArgs(MouseButtons.Left,1,10,y,0));
					if(isTwo && gridOD.SelectionMode==OpenPmsDental.UI.GridSelectionMode.MultiExtended && gridOD.ListGridRows.Count>1) {
						gridOD.SetSelected(1,true);
					}
					isChosen=true;
				}
				else if(control is OpenPmsDental.UI.ListBox listBox && listBox.Items.Count>0 && listBox.SelectionMode!=OpenPmsDental.UI.SelectionMode.None && listBox.SelectedIndices.Count==0) {
					listBox.SetSelected(0,true);
					isChosen=true;
				}
				else if(control is ElementHost elementHost && elementHost.Child!=null) {
					isChosen|=ChooseFirstWpf(elementHost.Child);
				}
			}
			return isChosen;
		}

		private static bool ChooseFirstWpf(System.Windows.DependencyObject dependencyObject) {
			if(dependencyObject is System.Windows.UIElement uIElement && (!uIElement.IsVisible || !uIElement.IsEnabled)) {
				return false;
			}
			if(dependencyObject is WpfControls.UI.Grid grid) {
				if(grid.ListGridRows.Count==0 || grid.SelectionMode==WpfControls.UI.GridSelectionMode.None || grid.GetSelectedIndex()!=-1) {
					return false;
				}
				grid.SetSelected(0,true);
				Raise(grid,"CellClick",new WpfControls.UI.GridClickEventArgs(0,0,System.Windows.Input.MouseButton.Left));
				return true;
			}
			if(dependencyObject is WpfControls.UI.ListBox listBox) {
				if(listBox.Items.Count==0 || listBox.SelectionMode==WpfControls.UI.SelectionMode.None || listBox.SelectedIndices.Count!=0) {
					return false;
				}
				listBox.SetSelected(0,true);
				return true;
			}
			bool isChosen=false;
			for(int i=0;i<System.Windows.Media.VisualTreeHelper.GetChildrenCount(dependencyObject);i++) {
				isChosen|=ChooseFirstWpf(System.Windows.Media.VisualTreeHelper.GetChild(dependencyObject,i));
			}
			return isChosen;
		}

		#region The text that is changed before a Save
		///<summary>What nothing else depends on, the most harmless first. No key, number, address of a server or name that somebody signs in with.</summary>
		private static readonly Regex[] _arrayRegexText=new[] { "Notes?$|^text(Box)?Note","Comment","Memo|Remark|Instruct","Descri|Descript","Address2|Title|Abbr","^text(Name|Carrier|CarrierName)$" }
			.Select(x => new Regex(x,RegexOptions.CultureInvariant)).ToArray();
		private static readonly Regex _regexNotText=new Regex("Url|Path|Key|Code|User|Password|Phone|Email|Num|Date|Server|Host|Port|Query|Xml|Html",RegexOptions.CultureInvariant);
		private const string ADDED=" run";

		///<summary>The boxes in which somebody can type now, by their names: what they have, and how it is replaced.</summary>
		private static List<(string name,Func<string> get,Action<string> set,int maxLength)> FindTexts(Control root) {
			List<(string name,Func<string> get,Action<string> set,int maxLength)> listTexts=new List<(string name,Func<string> get,Action<string> set,int maxLength)>();
			foreach(Control control in Ui.AllControls(root).Where(x => x.Visible).ToList()) {
				if(control is TextBoxBase textBoxBase && textBoxBase.Enabled && !textBoxBase.ReadOnly && !(control is TextBox textBox && textBox.UseSystemPasswordChar)) {
					listTexts.Add((control.Name,() => textBoxBase.Text,x => {
						textBoxBase.Focus();
						textBoxBase.Text=x;
						textBoxBase.Modified=true;
					},textBoxBase.MaxLength));
				}
				else if(control is ElementHost elementHost && elementHost.Child!=null) {
					FindTextsWpf(elementHost.Child,listTexts);
				}
			}
			return listTexts;
		}

		private static void FindTextsWpf(System.Windows.DependencyObject dependencyObject,List<(string name,Func<string> get,Action<string> set,int maxLength)> listTexts) {
			if(dependencyObject is System.Windows.UIElement uIElement && (!uIElement.IsVisible || !uIElement.IsEnabled)) {
				return;
			}
			if(dependencyObject is WpfControls.UI.TextBox textBox) {
				if(!textBox.ReadOnly) {
					listTexts.Add((textBox.Name,() => textBox.Text,x => textBox.Text=x,textBox.MaxLength));
				}
				return;
			}
			if(dependencyObject is WpfControls.UI.TextRich textRich) {
				if(!textRich.ReadOnly) {
					listTexts.Add((textRich.Name,() => textRich.Text,x => textRich.Text=x,0));
				}
				return;
			}
			if(dependencyObject is WpfControls.UI.TextVDouble || dependencyObject is WpfControls.UI.TextVDate || dependencyObject is WpfControls.UI.TextVInt || dependencyObject is WpfControls.UI.TextVTime) {
				System.Reflection.PropertyInfo propertyInfo=dependencyObject.GetType().GetProperty("Text")!;
				listTexts.Add((((System.Windows.FrameworkElement)dependencyObject).Name,() => propertyInfo.GetValue(dependencyObject) as string??"",x => propertyInfo.SetValue(dependencyObject,x),0));
				return;
			}
			for(int i=0;i<System.Windows.Media.VisualTreeHelper.GetChildrenCount(dependencyObject);i++) {
				FindTextsWpf(System.Windows.Media.VisualTreeHelper.GetChild(dependencyObject,i),listTexts);
			}
		}

		///<summary>As the window stands when it opens: what a record is called is there.</summary>
		private static void ShowFirstTabs(Control root) {
			foreach(OpenPmsDental.UI.TabControl tabControl in Ui.AllControls(root).OfType<OpenPmsDental.UI.TabControl>().Where(x => x.Visible && x.TabPages.Count>0 && x.SelectedIndex>0).ToList()) {
				tabControl.SelectedIndex=0;
			}
		}

		///<summary>Adds a word to one harmless text, as somebody would who corrects a record. "" as the name when the window has none.</summary>
		public static (string name,string before,string after) ChangeText(Control root) {
			(string name,string before,string after) changed=ChangeTextOrAmount(root);
			if(changed.name!="") {
				return changed;
			}
			//Of a window of settings: a whole number, else the next entry of a list.
			foreach(ValidNum validNum in Ui.AllControls(root).OfType<ValidNum>().Where(x => x.Visible && x.Enabled && !x.ReadOnly && x.Name!="")) {
				if(!int.TryParse(validNum.Text,out int number)) {
					continue;
				}
				string before=CleanText(validNum.Text);
				validNum.Focus();
				validNum.Text=(number+1).ToString();
				if(validNum.IsValid()) {
					return (validNum.Name,before,CleanText(validNum.Text));
				}
				validNum.Text=before;
			}
			return ("","","");
		}

		private static (string name,string before,string after) ChangeTextOrAmount(Control root) {
			ShowFirstTabs(root);
			List<(string name,Func<string> get,Action<string> set,int maxLength)> listTexts=FindTexts(root).Where(x => x.name!="" && !_regexNotText.IsMatch(x.name)).ToList();
			foreach(Regex regex in _arrayRegexText) {
				foreach((string name,Func<string> get,Action<string> set,int maxLength) in listTexts.Where(x => regex.IsMatch(x.name))) {
					string before=get()??"";
					string after=before.TrimEnd()+ADDED;
					if(maxLength>0 && after.Length>maxLength) {
						continue;
					}
					set(after);
					if(CleanText(get())==CleanText(after)) {
						return (name,CleanText(before),CleanText(after));
					}
					set(before);
				}
			}
			//Without such a text: an amount, else a box to check.
			foreach(ValidDouble validDouble in Ui.AllControls(root).OfType<ValidDouble>().Where(x => x.Visible && x.Enabled && !x.ReadOnly)) {
				if(!double.TryParse(validDouble.Text,out double amount)) {
					continue;
				}
				string before=CleanText(validDouble.Text);
				validDouble.Focus();
				validDouble.Text=(amount+1).ToString("n");
				return (validDouble.Name,before,CleanText(validDouble.Text));
			}
			foreach((string name,Func<bool> get,Action<bool> set) in FindChecks(root).Where(x => !_regexNotCheck.IsMatch(x.name))) {
				bool isBefore=get();
				set(!isBefore);
				if(get()!=isBefore) {
					return (name,isBefore.ToString(),(!isBefore).ToString());
				}
			}
			return ("","","");
		}

		///<summary>What would take the record out of its list, or lock it.</summary>
		private static readonly Regex _regexNotCheck=new Regex("Hid|Inactive|Delet|Lock|Disab|Exclude|Default|Active|Enabled|All",RegexOptions.CultureInvariant|RegexOptions.IgnoreCase);

		private static List<(string name,Func<bool> get,Action<bool> set)> FindChecks(Control root) {
			List<(string name,Func<bool> get,Action<bool> set)> listChecks=new List<(string name,Func<bool> get,Action<bool> set)>();
			foreach(Control control in Ui.AllControls(root).Where(x => x.Visible && x.Enabled).ToList()) {
				if(IsClickHandled(control)) {
					continue;
				}
				if(control is OpenPmsDental.UI.CheckBox checkBoxOD) {
					listChecks.Add((control.Name,() => checkBoxOD.Checked,x => checkBoxOD.Checked=x));
				}
				else if(control is System.Windows.Forms.CheckBox checkBox && checkBox.AutoCheck) {
					listChecks.Add((control.Name,() => checkBox.Checked,x => checkBox.Checked=x));
				}
				else if(control is ElementHost elementHost && elementHost.Child!=null) {
					foreach(WpfControls.UI.CheckBox checkBoxWpf in GetWpf(elementHost.Child).OfType<WpfControls.UI.CheckBox>().Where(x => Ui.GetField(x,"Click")==null)) {
						listChecks.Add((checkBoxWpf.Name,() => checkBoxWpf.Checked==true,x => checkBoxWpf.Checked=x));
					}
				}
			}
			return listChecks.Where(x => x.name!="").ToList();
		}

		///<summary>The window does something of its own when the box is clicked, as asking for a payment plan: then its mark alone says nothing.</summary>
		private static bool IsClickHandled(Control control) {
			return IsHandled(control,"s_clickEvent");
		}

		///<summary>By the field in which Windows Forms keeps the event's key.</summary>
		private static bool IsHandled(Control control,string field) {
			return GetHandler(control,field)!=null;
		}

		private static Delegate? GetHandler(Control control,string field) {
			System.Reflection.BindingFlags bindingFlags=System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.Static;
			object? key=typeof(Control).GetField(field,bindingFlags)?.GetValue(null);
			return key==null ? null : ((System.ComponentModel.EventHandlerList)typeof(System.ComponentModel.Component).GetProperty("Events",bindingFlags)!.GetValue(control)!)[key];
		}

		///<summary>Those that are shown and on.</summary>
		private static IEnumerable<System.Windows.DependencyObject> GetWpf(System.Windows.DependencyObject dependencyObject) {
			if(dependencyObject is System.Windows.UIElement uIElement && (!uIElement.IsVisible || !uIElement.IsEnabled)) {
				yield break;
			}
			yield return dependencyObject;
			for(int i=0;i<System.Windows.Media.VisualTreeHelper.GetChildrenCount(dependencyObject);i++) {
				foreach(System.Windows.DependencyObject child in GetWpf(System.Windows.Media.VisualTreeHelper.GetChild(dependencyObject,i))) {
					yield return child;
				}
			}
		}

		private static readonly Regex _regexLeaveEmpty=new Regex("Url|Path|Password|Phone|Email|Fax|SSN|Token|Secret|Server|Search|Filter",RegexOptions.CultureInvariant|RegexOptions.IgnoreCase);

		///<summary>Whatever a new record still lacks, by the kind of the box: an amount, a day, a number, a word, the first entry of a list. True when something was filled in.</summary>
		public static bool FillEverything(Control root) {
			bool isFilled=false;
			ShowFirstTabs(root);
			string GetText(Type type,string name) {
				switch(type.Name) {
					case "ValidDouble": case "TextVDouble":
						return "12.34";
					case "ValidDate": case "TextVDate":
						return DateTime.Today.ToShortDateString();
					case "ValidNum": case "TextVInt":
						return "1";
					case "ValidTime": case "TextVTime":
						return DateTime.Today.AddHours(9).ToShortTimeString();
				}
				return Regex.IsMatch(name,"Date") ? DateTime.Today.ToShortDateString() : Regex.IsMatch(name,"Hours|Minutes|Time") ? "1:00" : Regex.IsMatch(name,"Year") ? DateTime.Today.Year.ToString()
					: Regex.IsMatch(name,"Zip") ? "98101" : Regex.IsMatch(name,"Amount|Amt|Fee") ? "12.34" : "Trial"+DateTime.Now.ToString("HHmmss",System.Globalization.CultureInfo.InvariantCulture);
			}
			foreach(Control control in Ui.AllControls(root).Where(x => x.Visible && x.Enabled).ToList()) {
				switch(control) {
					case TextBoxBase textBoxBase when !textBoxBase.ReadOnly && string.IsNullOrWhiteSpace(textBoxBase.Text) && !_regexLeaveEmpty.IsMatch(control.Name):
						string text=GetText(control.GetType(),control.Name);
						textBoxBase.Focus();
						textBoxBase.Text=textBoxBase.MaxLength>0 && text.Length>textBoxBase.MaxLength ? text.Substring(text.Length-textBoxBase.MaxLength) : text;
						isFilled=true;
						break;
					case OpenPmsDental.UI.ComboBox comboBox when !comboBox.SelectionModeMulti && comboBox.SelectedIndex<=0 && comboBox.Items.Count>1:
						comboBox.SelectedIndex=1;//the first one is often "none"
						isFilled=true;
						break;
					case OpenPmsDental.UI.ListBox listBox when listBox.SelectionMode!=OpenPmsDental.UI.SelectionMode.None && listBox.SelectedIndices.Count==0 && listBox.Items.Count>0:
						listBox.SetSelected(0,true);
						isFilled=true;
						break;
					case ElementHost elementHost when elementHost.Child!=null:
						foreach(System.Windows.DependencyObject dependencyObject in GetWpf(elementHost.Child).ToList()) {
							isFilled|=FillWpf(dependencyObject,GetText);
						}
						break;
				}
			}
			return isFilled;
		}

		private static bool FillWpf(System.Windows.DependencyObject dependencyObject,Func<Type,string,string> funcGetText) {
			string name=(dependencyObject as System.Windows.FrameworkElement)?.Name??"";
			switch(dependencyObject) {
				case WpfControls.UI.ComboBox comboBox when comboBox.SelectedIndex<=0 && comboBox.Items.Count>1:
					comboBox.SelectedIndex=1;
					return true;
				case WpfControls.UI.ListBox listBox when listBox.SelectedIndices.Count==0 && listBox.Items.Count>0 && listBox.SelectionMode!=WpfControls.UI.SelectionMode.None:
					listBox.SetSelected(0,true);
					return true;
				case WpfControls.UI.TextBox textBox when textBox.ReadOnly:
					return false;
				case WpfControls.UI.TextBox _: case WpfControls.UI.TextVDouble _: case WpfControls.UI.TextVDate _: case WpfControls.UI.TextVInt _: case WpfControls.UI.TextVTime _:
					System.Reflection.PropertyInfo propertyInfo=dependencyObject.GetType().GetProperty("Text")!;
					if(!string.IsNullOrWhiteSpace(propertyInfo.GetValue(dependencyObject) as string) || _regexLeaveEmpty.IsMatch(name)) {
						return false;
					}
					propertyInfo.SetValue(dependencyObject,funcGetText(dependencyObject.GetType(),name));
					return true;
			}
			return false;
		}

		#region The row of a new record
		private const int MAX_ROWS_READ=2000;

		///<summary>select: as one click on it.</summary>
		private static IEnumerable<(string row,Action press,Action select)> GetRows(Control root) {
			foreach(Control control in Ui.AllControls(root).Where(x => x.Visible).ToList()) {
				if(control is GridOD gridOD && IsOpenedByRow(gridOD)) {
					for(int i=0;i<Math.Min(gridOD.ListGridRows.Count,MAX_ROWS_READ);i++) {
						int row=i;
						yield return (gridOD.Name+"|"+string.Join("|",gridOD.ListGridRows[i].Cells.Select(x => x.Text)),() => DoubleClickRow(gridOD,row),() => SelectRow(gridOD,row));
					}
				}
				else if(control is OpenPmsDental.UI.ListBox listBox && IsHandled(listBox,"s_doubleClickEvent")) {
					for(int i=0;i<Math.Min(listBox.Items.Count,MAX_ROWS_READ);i++) {
						int item=i;
						yield return (listBox.Name+"|"+listBox.Items.GetTextShowingAt(i),() => {
							listBox.SelectedIndex=item;
							Ui.Call(listBox,"OnDoubleClick",EventArgs.Empty);
						},() => listBox.SelectedIndex=item);
					}
				}
				else if(control is ElementHost elementHost && elementHost.Child!=null) {
					foreach(WpfControls.UI.Grid grid in GetWpf(elementHost.Child).OfType<WpfControls.UI.Grid>().Where(x => Ui.GetField(x,"CellDoubleClick")!=null).ToList()) {
						for(int i=0;i<Math.Min(grid.ListGridRows.Count,MAX_ROWS_READ);i++) {
							int row=i;
							yield return (grid.Name+"|"+string.Join("|",grid.ListGridRows[i].Cells.Select(x => x.Text)),() => {
								if(grid.SelectionMode!=WpfControls.UI.GridSelectionMode.None) {
									grid.SetSelected(row,true);
								}
								Raise(grid,"CellDoubleClick",new WpfControls.UI.GridClickEventArgs(0,row,System.Windows.Input.MouseButton.Left));
							},() => {
								if(grid.SelectionMode!=WpfControls.UI.GridSelectionMode.None) {
									grid.SetSelected(row,true);
								}
								Raise(grid,"CellClick",new WpfControls.UI.GridClickEventArgs(0,row,System.Windows.Input.MouseButton.Left));
							});
						}
					}
				}
			}
		}

		///<summary>The rows of its grids that can be opened, as they are shown.</summary>
		public static List<string> ReadRows(Control root) {
			return GetRows(root).Select(x => x.row).ToList();
		}

		///<summary>The rows that were not there before, one with the text that was typed first, then those of the grid with the fewest: a new record can change others too, as the balance beside each.</summary>
		public static List<Clickable> FindNewRows(Control root,List<string> listRowsBefore,string text) {
			List<string> listLeft=listRowsBefore.ToList();
			List<(string row,Action press,Action select)> listNew=GetRows(root).Where(x => !listLeft.Remove(x.row)).ToList();
			return listNew.OrderBy(x => text!="" && CleanText(x.row).Contains(text,StringComparison.Ordinal) ? 0 : 1).ThenBy(x => listNew.Count(y => y.row.Split('|')[0]==x.row.Split('|')[0])).Select(x => new Clickable { Key="the new row of "+x.row.Split('|')[0],Kind=ClickKind.Row,Press=x.press,Select=x.select }).ToList();
		}
		#endregion The row of a new record

		private static readonly Regex _regexName=new Regex("^text(Box)?(User|Carrier|Clinic|Item|Employer|Contact|Supplier|Lab|Pharm|Store|School|Site|County|Zip)?(Name|LName|FName|Desc|Descr|Descript|Description|Title|Abbr|Carrier|City|State|Subject|Drug|Manufacturer|Category|Emp|MedName|GenericName|County|Site)$",
			RegexOptions.CultureInvariant|RegexOptions.IgnoreCase);

		///<summary>What a new record is asked for first: its name. Each empty box for one gets a made-up word. False when there is none.</summary>
		public static bool FillNames(Control root) {
			bool isFilled=false;
			ShowFirstTabs(root);
			foreach((string name,Func<string> get,Action<string> set,int maxLength) in FindTexts(root).Where(x => _regexName.IsMatch(x.name) && string.IsNullOrWhiteSpace(x.get()))) {
				string text="Trial"+DateTime.Now.ToString("HHmmss",System.Globalization.CultureInfo.InvariantCulture);//none is there twice
				set(maxLength>0 && text.Length>maxLength ? text.Substring(text.Length-maxLength) : text);
				isFilled=true;
			}
			return isFilled;
		}

		///<summary>Null when the window does not have it.</summary>
		public static string? ReadText(Control root,string name) {
			(string name,Func<string> get,Action<string> set,int maxLength) found=FindTexts(root).FirstOrDefault(x => x.name==name);
			if(found.get==null) {
				(string name,Func<bool> get,Action<bool> set) check=FindChecks(root).FirstOrDefault(x => x.name==name);
				string? chosen=check.get?.Invoke().ToString()??ReadChosen(root,name);
				return chosen==null ? null : CleanText(chosen);
			}
			return CleanText(found.get());
		}

		///<summary>Of typed.tsv: the window, the name of one of its controls, and what goes into it. For a window that saves nothing, or says no, until it has just that.</summary>
		public static List<(string window,string name,string value)> Typed=new List<(string window,string name,string value)>();
		///<summary>Of everysave.tsv: windows whose Save is tried for each way that opens them, not only for the first ones.</summary>
		public static HashSet<string> EverySave=new HashSet<string>(StringComparer.Ordinal);
		///<summary>As a value of typed.tsv: the button is pressed, and in the list that opens the first row is chosen.</summary>
		public const string PICK="pick";
		///<summary>As a value of typed.tsv: the button is pressed, and what it asks answered with Yes.</summary>
		public const string PRESS="press";

		///<summary>Puts one value of typed.tsv into the control. Null when the window does not show it, or it does not take the value; else what it showed before and shows now.</summary>
		public static (string before,string after)? Type(Control root,string name,string value) {
			string? before=ReadText(root,name);
			Match matchOnly=Regex.Match(value,@"^\?(\w+) ");
			if(matchOnly.Success) {
				if(FindNamed(root,matchOnly.Groups[1].Value)==null) {
					return (before??"",before??"");//rightly left alone
				}
				value=value.Substring(matchOnly.Length);
			}
			string text=value.Replace("{today}",DateTime.Today.ToShortDateString()).Replace("{yesterday}",DateTime.Today.AddDays(-1).ToShortDateString()).Replace("{nextmonth}",DateTime.Today.AddMonths(1).ToShortDateString())
				.Replace("{word}","Trial"+DateTime.Now.ToString("HHmmss",System.Globalization.CultureInfo.InvariantCulture));
			text=Regex.Replace(text,@"\{=(\w+)(?:\|([^}]*))?\}",x => {
				string other=Ui.AllControls(root).FirstOrDefault(y => y.Name==x.Groups[1].Value)?.Text??"";
				return x.Groups[2].Success && (!double.TryParse(other,out double amount) || amount==0) ? x.Groups[2].Value : other;
			});
			Match matchCell=Regex.Match(name,@"^(\w+)\[(.+)\]$");
			if(matchCell.Success) {
				if(before==null) {
					return null;
				}
				GridOD gridOD=Ui.AllControls(root).OfType<GridOD>().First(x => x.Visible && x.Name==matchCell.Groups[1].Value);
				int column=gridOD.Columns.ToList().FindIndex(x => x.Heading==matchCell.Groups[2].Value);
				gridOD.ListGridRows[0].Cells[column].Text=text;
				(Ui.GetField(gridOD,"CellLeave") as Delegate)?.DynamicInvoke(gridOD,new ODGridClickEventArgs(column,0,MouseButtons.Left));
				return (before,ReadText(root,name)??"");
			}
			(string name,Func<string> get,Action<string> set,int maxLength) box=FindTexts(root).FirstOrDefault(x => x.name==name);
			if(box.set!=null) {
				box.set(text);
				return (before??"",ReadText(root,name)??"");
			}
			object? control=FindNamed(root,name);
			int index=value.StartsWith("#",StringComparison.Ordinal) ? int.Parse(value.Substring(1),System.Globalization.CultureInfo.InvariantCulture) : -1;
			switch(control) {
				case OpenPmsDental.UI.CheckBox checkBox:
					checkBox.Checked=value=="other" ? !checkBox.Checked : value=="on";
					break;
				case System.Windows.Forms.CheckBox checkBox:
					checkBox.Checked=value=="other" ? !checkBox.Checked : value=="on";
					break;
				case WpfControls.UI.CheckBox checkBox:
					checkBox.Checked=value=="other" ? checkBox.Checked!=true : value=="on";
					break;
				case RadioButton radioButton:
					radioButton.Checked=true;
					break;
				case OpenPmsDental.UI.ComboBox comboBox when index>=0 && index<comboBox.Items.Count:
					comboBox.SelectedIndex=index;
					break;
				case WpfControls.UI.ComboBox comboBox when index>=0 && index<comboBox.Items.Count:
					comboBox.SelectedIndex=index;
					break;
				case OpenPmsDental.UI.ListBox listBox when index>=0 && index<listBox.Items.Count:
					listBox.SelectedIndex=index;
					break;
				case WpfControls.UI.ListBox listBox when index>=0 && index<listBox.Items.Count:
					listBox.SelectedIndex=index;
					break;
				case GridOD gridOD when index>=0 && index<gridOD.ListGridRows.Count:
					gridOD.SetSelected(index,true);
					(Ui.GetField(gridOD,"CellClick") as Delegate)?.DynamicInvoke(gridOD,new ODGridClickEventArgs(0,index,MouseButtons.Left));
					break;
				default:
					return null;
			}
			(Ui.GetField(control,"SelectionChangeCommitted") as EventHandler)?.Invoke(control,EventArgs.Empty);//as the mouse does; setting it from code does not say so
			if(ReadText(root,name)!=before && control is Control controlClicked && (control is OpenPmsDental.UI.CheckBox || control is System.Windows.Forms.CheckBox || control is RadioButton)) {
				(GetHandler(controlClicked,"s_clickEvent") as EventHandler)?.Invoke(control,EventArgs.Empty);
			}
			return (before??"",ReadText(root,name)??"");
		}

		private static object? FindNamed(Control root,string name) {
			foreach(Control control in Ui.AllControls(root).Where(x => x.Visible && x.Enabled).ToList()) {
				if(control.Name==name) {
					return control;
				}
				if(control is ElementHost elementHost && elementHost.Child!=null) {
					object? found=GetWpf(elementHost.Child).FirstOrDefault(x => x is System.Windows.FrameworkElement frameworkElement && frameworkElement.Name==name);
					if(found!=null) {
						return found;
					}
				}
			}
			return null;
		}

		///<summary>What a list or a cell shows; null for any other control.</summary>
		private static string? ReadChosen(Control root,string name) {
			Match matchCell=Regex.Match(name,@"^(\w+)\[(.+)\]$");
			if(matchCell.Success) {
				GridOD? gridOD=Ui.AllControls(root).OfType<GridOD>().FirstOrDefault(x => x.Visible && x.Name==matchCell.Groups[1].Value);
				int column=gridOD?.Columns.ToList().FindIndex(x => x.Heading==matchCell.Groups[2].Value)??-1;
				return gridOD==null || column<0 || gridOD.ListGridRows.Count==0 || column>=gridOD.ListGridRows[0].Cells.Count ? null : gridOD.ListGridRows[0].Cells[column].Text;
			}
			switch(FindNamed(root,name)) {
				case OpenPmsDental.UI.CheckBox checkBox:
					return checkBox.Checked.ToString();
				case System.Windows.Forms.CheckBox checkBox:
					return checkBox.Checked.ToString();
				case WpfControls.UI.CheckBox checkBox:
					return (checkBox.Checked==true).ToString();
				case RadioButton radioButton:
					return radioButton.Checked.ToString();
				case OpenPmsDental.UI.ComboBox comboBox:
					return comboBox.GetStringSelectedItems();
				case WpfControls.UI.ComboBox comboBox:
					return comboBox.GetStringSelectedItems();
				case OpenPmsDental.UI.ListBox listBox:
					return listBox.GetStringSelectedItems();
				case WpfControls.UI.ListBox listBox:
					return listBox.GetStringSelectedItems();
			}
			return null;
		}

		///<summary>Of a window that was opened again: what is not on the page it opens with stands on the first one, where it was typed.</summary>
		public static string? ReadTextAgain(Control root,string name) {
			string? text=ReadText(root,name);
			if(text!=null) {
				return text;
			}
			ShowFirstTabs(root);
			return ReadText(root,name);
		}

		private static readonly Regex _regexBesideKey=new Regex(@"(^|/)but\w*(Today|Now|None|Pick|Select|Clear|Snomed|Icd9|Icd10|Loinc|RxNorm|Cpt|Hcpcs|Cvx)\w*$",RegexOptions.CultureInvariant);
		private static readonly Regex _regexBesideText=new Regex(@"^(Today|Now|None|Clear|Pick|Select|\.\.\.)$",RegexOptions.CultureInvariant);

		///<summary>A button that puts something into the field beside it: Today, None, or one that opens a list to choose from.</summary>
		public static bool IsBesideField(Clickable clickable) {
			return clickable.Kind==ClickKind.Button && (_regexBesideKey.IsMatch(clickable.Key) || _regexBesideText.IsMatch(clickable.Text));
		}

		///<summary>Whatever the window's boxes and lists show, also those in which nobody can type, by their names.</summary>
		public static Dictionary<string,string> ReadEverything(Control root) {
			Dictionary<string,string> dictShown=new Dictionary<string,string>(StringComparer.Ordinal);
			foreach(Control control in Ui.AllControls(root).Where(x => x.Visible).ToList()) {
				if(control is ElementHost elementHost && elementHost.Child!=null) {
					foreach(System.Windows.DependencyObject dependencyObject in GetWpf(elementHost.Child).ToList()) {
						string name=(dependencyObject as System.Windows.FrameworkElement)?.Name??"";
						string? shown=dependencyObject switch {
							WpfControls.UI.CheckBox checkBox => (checkBox.Checked==true).ToString(),
							WpfControls.UI.ComboBox comboBox => comboBox.GetStringSelectedItems(),
							WpfControls.UI.ListBox listBox => listBox.GetStringSelectedItems(),
							_ => dependencyObject.GetType().Namespace=="WpfControls.UI" && Regex.IsMatch(dependencyObject.GetType().Name,"^Text(Box|Rich|V[A-Z])") ? dependencyObject.GetType().GetProperty("Text")?.GetValue(dependencyObject) as string : null,
						};
						if(name!="" && shown!=null) {
							dictShown[name]=CleanText(shown);
						}
					}
					continue;
				}
				string? text=control switch {
					TextBoxBase textBoxBase => textBoxBase.Text,
					OpenPmsDental.UI.CheckBox checkBox => checkBox.Checked.ToString(),
					OpenPmsDental.UI.ComboBox comboBox => comboBox.GetStringSelectedItems(),
					OpenPmsDental.UI.ListBox listBox => listBox.GetStringSelectedItems(),
					DateTimePicker dateTimePicker => dateTimePicker.Value.ToShortDateString(),
					_ => null,
				};
				if(control.Name!="" && text!=null) {
					dictShown[control.Name]=CleanText(text);
				}
			}
			return dictShown;
		}

		///<summary>In a list to choose from: this row, the last one when it has fewer. False when there is none.</summary>
		public static bool ChooseRow(Control root,int row) {
			foreach(Control control in Ui.AllControls(root).Where(x => x.Visible && x.Enabled).ToList()) {
				if(control is GridOD gridOD && gridOD.ListGridRows.Count>0 && gridOD.SelectionMode!=OpenPmsDental.UI.GridSelectionMode.None) {
					SelectRow(gridOD,Math.Min(row,gridOD.ListGridRows.Count-1));
					return true;
				}
				if(control is OpenPmsDental.UI.ListBox listBox && listBox.Items.Count>0) {
					listBox.SelectedIndex=Math.Min(row,listBox.Items.Count-1);
					return true;
				}
				if(control is ElementHost elementHost && elementHost.Child!=null) {
					foreach(System.Windows.DependencyObject dependencyObject in GetWpf(elementHost.Child).ToList()) {
						if(dependencyObject is WpfControls.UI.Grid grid && grid.ListGridRows.Count>0 && grid.SelectionMode!=WpfControls.UI.GridSelectionMode.None) {
							int rowWpf=Math.Min(row,grid.ListGridRows.Count-1);
							grid.SetSelected(rowWpf,true);
							Raise(grid,"CellClick",new WpfControls.UI.GridClickEventArgs(0,rowWpf,System.Windows.Input.MouseButton.Left));
							return true;
						}
						if(dependencyObject is WpfControls.UI.ListBox listBoxWpf && listBoxWpf.Items.Count>0) {
							listBoxWpf.SelectedIndex=Math.Min(row,listBoxWpf.Items.Count-1);
							return true;
						}
					}
				}
			}
			return false;
		}

		///<summary>The same words, or the same number or day written in another way.</summary>
		public static bool IsSame(string? shown,string after) {
			return shown==after || (double.TryParse(shown,out double numberShown) && double.TryParse(after,out double number) && numberShown==number)
				|| (DateTime.TryParse(shown,out DateTime dateShown) && DateTime.TryParse(after,out DateTime date) && dateShown==date);
		}

		///<summary>What stands in the window's other boxes, by which one record is told from another.</summary>
		public static string ReadOtherTexts(Control root,string name) {
			return string.Join("|",FindTexts(root).Where(x => x.name!=name).OrderBy(x => x.name,StringComparer.Ordinal).Select(x => x.name+"="+CleanText(x.get())));
		}

		private static string CleanText(string? text) {
			return Regex.Replace(text??"",@"\s+"," ").Trim();
		}
		#endregion The text that is changed before a Save

		///<summary>A double click begins with a click, and some windows note the row there.</summary>
		///<summary>Most windows are told of the cell; a few, as the list of ERAs, only of the double click.</summary>
		private static bool IsOpenedByRow(GridOD gridOD) {
			return Ui.GetField(gridOD,"CellDoubleClick")!=null || IsHandled(gridOD,"s_doubleClickEvent");
		}

		internal static void SelectRow(GridOD gridOD,int row) {
			if(gridOD.SelectionMode==OpenPmsDental.UI.GridSelectionMode.OneCell) {
				gridOD.SetSelected(new System.Drawing.Point(0,row));
			}
			else if(gridOD.SelectionMode!=OpenPmsDental.UI.GridSelectionMode.None) {
				gridOD.SetAll(false);
				gridOD.SetSelected(row,true);
			}
			(Ui.GetField(gridOD,"CellClick") as Delegate)?.DynamicInvoke(gridOD,new ODGridClickEventArgs(0,row,MouseButtons.Left));
		}

		internal static void DoubleClickRow(GridOD gridOD,int row) {
			SelectRow(gridOD,row);
			if(Ui.GetField(gridOD,"CellDoubleClick")==null) {
				Ui.Call(gridOD,"OnDoubleClick",new MouseEventArgs(MouseButtons.Left,2,10,Enumerable.Range(0,gridOD.Height).FirstOrDefault(x => gridOD.PointToRow(x)==row),0));
				return;
			}
			InProcChecks.DoubleClickRowOnThread(gridOD,row);
		}

		#region Windows Forms
		private static void Walk(Control control,string prefix,List<Clickable> listClickables) {
			foreach(Control child in control.Controls.Cast<Control>().ToList()) {
				if(!child.Visible || child.Width<2 || child.Height<2) {
					continue;
				}
				string name=child.Name??"";
				if(child.ContextMenuStrip!=null && child.Enabled && !(child is TextBoxBase) && (!(child is GridOD gridWithMenu) || gridWithMenu.ListGridRows.Count>0)) {
					AddContextMenu(child,Join(prefix,name+":context"),listClickables);
				}
				switch(child) {
					case MenuOD menuOD:
						AddItems(menuOD.GetMenuItems(),Join(prefix,"menu:"),listClickables);
						continue;
					case ToolBarOD toolBarOD:
						AddToolBar(toolBarOD,prefix,listClickables);
						continue;
					case ModuleBar moduleBar:
						AddModules(moduleBar,listClickables);
						continue;
					case GridOD gridOD:
						if(gridOD.Enabled && IsOpenedByRow(gridOD) && IsEveryRow(Join(prefix,name))) {
							for(int i=0;i<Math.Min(gridOD.ListGridRows.Count,MAX_ROWS);i++) {
								int row=i;
								Add(listClickables,prefix,name+":row "+Clean(gridOD.ListGridRows[i].Cells.Select(x => x.Text).FirstOrDefault(x => !string.IsNullOrWhiteSpace(x))),"",ClickKind.Row,
									() => DoubleClickRow(gridOD,row));
							}
						}
						else if(gridOD.Enabled && Ui.GetField(gridOD,"CellClick")!=null && IsEveryRow(Join(prefix,name))) {//links in the cells
							for(int i=0;i<Math.Min(gridOD.ListGridRows.Count,MAX_ROWS);i++) {
								for(int j=0;j<gridOD.ListGridRows[i].Cells.Count;j++) {
									int row=i;
									int column=j;
									Add(listClickables,prefix,name+":row "+Clean(gridOD.ListGridRows[i].Cells.Select(x => x.Text).FirstOrDefault(x => !string.IsNullOrWhiteSpace(x)))+", column "+(j+1),"",
										ClickKind.Row,() => (Ui.GetField(gridOD,"CellClick") as Delegate)?.DynamicInvoke(gridOD,new ODGridClickEventArgs(column,row,MouseButtons.Left)));
								}
							}
						}
						else if(gridOD.Enabled && gridOD.ListGridRows.Count>0 && IsOpenedByRow(gridOD)) {
							Add(listClickables,prefix,name+":first row","",ClickKind.Row,() => DoubleClickRow(gridOD,0));
						}
						continue;
					case OpenPmsDental.UI.ListBox listBox when listBox.Enabled && IsEveryRow(Join(prefix,name)):
						for(int i=0;i<Math.Min(listBox.Items.Count,MAX_ROWS);i++) {
							int item=i;
							Add(listClickables,prefix,name+":row "+Clean(listBox.Items.GetTextShowingAt(i)),"",ClickKind.Row,() => {
								//Below the lower edge for a row that is not scrolled into view: the list counts on from there.
								int y=Enumerable.Range(0,20000).First(x => listBox.IndexFromPoint(new System.Drawing.Point(5,x))==item);
								Ui.Call(listBox,"OnMouseDown",new MouseEventArgs(MouseButtons.Left,1,5,y,0));
							});
						}
						continue;
					case OpenPmsDental.UI.TabControl tabControl:
						for(int i=0;i<tabControl.TabPages.Count;i++) {
							int index=i;
							if(tabControl.TabPages[i].Enabled) {
								Add(listClickables,prefix,name+":"+Clean(tabControl.TabPages[i].Text),"",ClickKind.Tab,() => tabControl.SelectedIndex=index);
							}
						}
						break;
					case TreeView treeView://the pages of Preferences
						foreach(TreeNode treeNode in GetNodes(treeView.Nodes).Where(x => x.Tag is Control)) {
							Add(listClickables,prefix,name+":"+Clean(treeNode.Text),"",ClickKind.Tab,() => treeView.SelectedNode=treeNode);
						}
						continue;
					case System.Windows.Forms.TabControl tabControl:
						foreach(System.Windows.Forms.TabPage tabPage in tabControl.TabPages) {
							Add(listClickables,prefix,name+":"+Clean(tabPage.Text),"",ClickKind.Tab,() => tabControl.SelectedTab=tabPage);
						}
						break;
					case ElementHost elementHost:
						if(elementHost.Child!=null) {
							WalkWpf(elementHost.Child,prefix,listClickables);
						}
						continue;
					case System.Windows.Forms.Button button:
						if(button.Enabled) {
							Add(listClickables,prefix,name,button.Text,ClickKind.Button,button.PerformClick);
						}
						continue;
					case LinkLabel linkLabel:
						if(linkLabel.Enabled) {
							Add(listClickables,prefix,name,linkLabel.Text,ClickKind.Button,() => Ui.Call(linkLabel,"OnLinkClicked",
								new LinkLabelLinkClickedEventArgs(linkLabel.Links.Count>0 ? linkLabel.Links[0] : new LinkLabel.Link())));
						}
						continue;
				}
				if(child is ControlAppt) {
					AddSchedule(child,listClickables);
				}
				//The modules, the panels beside them and the pages of a window have buttons of the same name.
				bool isPart=child is UserControl && child.GetType().Namespace!="System.Windows.Forms" && child.GetType().Namespace!="OpenPmsDental.UI";
				Walk(child,isPart ? child.GetType().Name : prefix,listClickables);
			}
		}

		private static IEnumerable<TreeNode> GetNodes(TreeNodeCollection treeNodeCollection) {
			return treeNodeCollection.Cast<TreeNode>().SelectMany(x => GetNodes(x.Nodes).Prepend(x));
		}

		///<summary>What a right click shows, for the first row of a grid.</summary>
		private static void AddContextMenu(Control control,string prefix,List<Clickable> listClickables) {
			int count=listClickables.Count;
			AddItems(control.ContextMenuStrip!.Items,prefix,listClickables);
			foreach(Clickable clickable in listClickables.Skip(count)) {
				string text=clickable.Key.Substring(prefix.Length);
				clickable.Press=() => {
					if(control is GridOD gridOD) {
						int y=Enumerable.Range(0,gridOD.Height).FirstOrDefault(x => gridOD.PointToRow(x)==0);
						Ui.Call(gridOD,"OnMouseDown",new MouseEventArgs(MouseButtons.Right,1,10,y,0));//it chooses the row, and some windows make their menu here
					}
					ContextMenuStrip? contextMenuStrip=control.ContextMenuStrip;
					if(contextMenuStrip==null) {
						return;
					}
					//As a right click: the menu is made ready for what is chosen, and may then not offer it.
					System.ComponentModel.CancelEventArgs cancelEventArgs=new System.ComponentModel.CancelEventArgs();
					Ui.Call(contextMenuStrip,"OnOpening",cancelEventArgs);
					List<Clickable> listOffered=new List<Clickable>();
					AddItems(contextMenuStrip.Items,"",listOffered);
					Clickable? clickableOffered=cancelEventArgs.Cancel ? null : listOffered.FirstOrDefault(x => text.EndsWith(x.Key,StringComparison.Ordinal));
					clickableOffered?.Press();
				};
			}
		}

		private static void AddItems(ToolStripItemCollection toolStripItemCollection,string prefix,List<Clickable> listClickables) {
			foreach(ToolStripMenuItem toolStripMenuItem in toolStripItemCollection.OfType<ToolStripMenuItem>().ToList()) {
				if(!toolStripMenuItem.Available || !toolStripMenuItem.Enabled || Clean(toolStripMenuItem.Text)=="") {
					continue;
				}
				string key=prefix+(prefix.EndsWith(":",StringComparison.Ordinal) ? "" : " > ")+Clean(toolStripMenuItem.Text);
				if(toolStripMenuItem.DropDownItems.Count>0) {
					AddItems(toolStripMenuItem.DropDownItems,key,listClickables);
					continue;
				}
				listClickables.Add(new Clickable { Key=key,Text=Clean(toolStripMenuItem.Text),Kind=ClickKind.Button,Press=toolStripMenuItem.PerformClick });
			}
		}

		private static void AddToolBar(ToolBarOD toolBarOD,string prefix,List<Clickable> listClickables) {
			foreach(ODToolBarButton toolBarButton in ((IEnumerable)toolBarOD.Buttons).Cast<ODToolBarButton>().ToList()) {
				if(!toolBarButton.Enabled || toolBarButton.Style==ODToolBarButtonStyle.Label || toolBarButton.Style==ODToolBarButtonStyle.Separator) {
					continue;
				}
				string text=Clean(toolBarButton.Text)!="" ? Clean(toolBarButton.Text) : Clean(toolBarButton.ToolTipText);
				string name=toolBarOD.Name+":"+(text!="" ? text : Clean(toolBarButton.Tag));
				Add(listClickables,prefix,name,text,ClickKind.Button,() => Ui.Call(toolBarOD,"PerformButtonClick",toolBarButton));
				if(toolBarButton.ContextMenuStripDropDown!=null) {
					AddItems(toolBarButton.ContextMenuStripDropDown.Items,Join(prefix,name),listClickables);
				}
			}
		}

		private static void AddModules(ModuleBar moduleBar,List<Clickable> listClickables) {
			List<ModuleBarButton> listButtons=(List<ModuleBarButton>)Ui.GetField(moduleBar,"_listButtons");
			for(int i=0;i<listButtons.Count;i++) {
				int index=i;
				Add(listClickables,"","module:"+listButtons[i].ModuleType,"",ClickKind.Tab,() => {//as InProcChecks.GoToModule
					Ui.SetField(moduleBar,"_selectedIndexPrevious",Ui.GetField(moduleBar,"_selectedIndex"));
					Ui.SetField(moduleBar,"_selectedIndex",index);
					moduleBar.Invalidate();
					Ui.Call(moduleBar,"OnButtonClicked",listButtons[index],false);
				});
			}
		}

		///<summary>The schedule draws its appointments itself, so there is no control to press.</summary>
		private static void AddSchedule(Control controlAppt,List<Clickable> listClickables) {
			ControlApptPanel? controlApptPanel=Ui.GetField(controlAppt,"contrApptPanel") as ControlApptPanel;
			if(controlApptPanel==null) {
				return;
			}
			DataRow? dataRow=controlApptPanel.TableAppointments?.Rows.Cast<DataRow>().FirstOrDefault(x => PIn.Long(x["PatNum"].ToString())!=0
				&& new[] { ApptStatus.Scheduled,ApptStatus.Complete }.Contains(PIn.Enum<ApptStatus>(x["AptStatus"].ToString())));//and no note
			if(dataRow!=null) {
				long aptNum=PIn.Long(dataRow["AptNum"].ToString());
				Add(listClickables,"ControlAppt","the first appointment","",ClickKind.Row,() => {
					controlApptPanel.SelectedAptNum=aptNum;
					Ui.Call(controlAppt,"contrApptPanel_ApptDoubleClicked",controlApptPanel,new ApptEventArgs { Appt=new Appointment { AptNum=aptNum,PatNum=PIn.Long(dataRow["PatNum"].ToString()) } });
				});
				AddMenuOfSchedule(controlAppt,"menuApt","the first appointment:context",() => {
					controlApptPanel.SelectedAptNum=aptNum;
					Ui.Call(controlAppt,"ContrApptPanel_ApptRightClicked",controlApptPanel,new ApptRightClickEventArgs());
				},listClickables);
			}
			else if(AptNum!=0) {
				Add(listClickables,"ControlAppt","day:with an appointment","",ClickKind.Tab,() => {
					Ui.Call(controlAppt,"SetView",ApptViewNum,false);
					((ControlAppt)controlAppt).ModuleSelectedGoToAppt(AptNum,AptDate);
				});
			}
			List<Operatory> listOperatories=Operatories.GetDeepCopy(true);
			if(listOperatories.Count>0) {
				Add(listClickables,"ControlAppt","an empty time","",ClickKind.Row,() => Ui.Call(controlAppt,"contrApptPanel_ApptMainAreaDoubleClicked",controlApptPanel,
					new ApptMainClickEventArgs { DateT=controlApptPanel.DateSelected.Date.AddHours(6),OpNum=listOperatories[0].OperatoryNum }));
				AddMenuOfSchedule(controlAppt,"menuBlockout","an empty time:context",() => Ui.Call(controlAppt,"ContrApptPanel_ApptMainAreaRightClicked",controlApptPanel,
					new ApptMainClickEventArgs { DateT=controlApptPanel.DateSelected.Date.AddHours(6),OpNum=listOperatories[0].OperatoryNum }),listClickables);
			}
		}

		///<summary>The schedule shows its menus itself: a right click makes them ready, and the entry is pressed when the menu is still offering it.</summary>
		private static void AddMenuOfSchedule(Control controlAppt,string field,string name,Action rightClick,List<Clickable> listClickables) {
			if(!(Ui.GetField(controlAppt,field) is ContextMenuStrip contextMenuStrip)) {
				return;
			}
			int count=listClickables.Count;
			string prefix=Join("ControlAppt",name);
			AddItems(contextMenuStrip.Items,prefix,listClickables);
			foreach(Clickable clickable in listClickables.Skip(count)) {
				string text=clickable.Key.Substring(prefix.Length);
				if(_regexChangesAppointment.IsMatch(clickable.Text)) {
					clickable.Kind=ClickKind.Save;//last: the others need the appointment as it is
				}
				clickable.Press=() => {
					rightClick();
					List<Clickable> listOffered=new List<Clickable>();
					AddItems(contextMenuStrip.Items,"",listOffered);
					Clickable? clickableOffered=listOffered.FirstOrDefault(x => text.EndsWith(x.Key,StringComparison.Ordinal));
					contextMenuStrip.Close();
					clickableOffered?.Press();
				};
			}
		}
		#endregion Windows Forms

		#region WPF
		private static void WalkWpf(System.Windows.DependencyObject dependencyObject,string prefix,List<Clickable> listClickables) {
			if(dependencyObject is System.Windows.UIElement uIElement && (!uIElement.IsVisible || !uIElement.IsEnabled)) {
				return;
			}
			string name=(dependencyObject as System.Windows.FrameworkElement)?.Name??"";
			switch(dependencyObject) {
				case WindowsFormsHost windowsFormsHost:
					if(windowsFormsHost.Child!=null) {
						Walk(windowsFormsHost.Child,prefix,listClickables);
					}
					return;
				case WpfControls.UI.Button button:
					Add(listClickables,prefix,name,button.Text,ClickKind.Button,() => Raise(button,"Click",EventArgs.Empty));
					return;
				case WpfControls.UI.LinkLabel linkLabel:
					Add(listClickables,prefix,name,linkLabel.Text,ClickKind.Button,() => Raise(linkLabel,"LinkClicked",EventArgs.Empty));
					return;
				case WpfControls.UI.ToolBarButton toolBarButton:
					if(toolBarButton.HasClick) {
						Add(listClickables,prefix,"toolbar:"+(Clean(toolBarButton.Text)!="" ? Clean(toolBarButton.Text) : Clean(toolBarButton.ToolTipText)),toolBarButton.Text,ClickKind.Button,
							toolBarButton.PerformClick);
					}
					return;
				case WpfControls.UI.Menu menu:
					AddItemsWpf(menu.GetMenuItems(),Join(prefix,"menu:"),listClickables);
					return;
				case WpfControls.UI.Grid grid:
					if(grid.ListGridRows.Count>0 && Ui.GetField(grid,"CellDoubleClick")!=null) {
						Add(listClickables,prefix,name+":first row","",ClickKind.Row,() => {
							if(grid.SelectionMode!=WpfControls.UI.GridSelectionMode.None) {
								grid.SetSelected(0,true);
							}
							Raise(grid,"CellDoubleClick",new WpfControls.UI.GridClickEventArgs(0,0,System.Windows.Input.MouseButton.Left));
						});
					}
					return;
				case System.Windows.Controls.TabControl tabControl:
					for(int i=0;i<tabControl.Items.Count;i++) {
						int index=i;
						string text=Clean((tabControl.Items[i] as System.Windows.Controls.HeaderedContentControl)?.Header);
						Add(listClickables,prefix,name+":"+(text!="" ? text : (i+1).ToString(System.Globalization.CultureInfo.InvariantCulture)),"",ClickKind.Tab,() => tabControl.SelectedIndex=index);
					}
					break;
			}
			for(int i=0;i<System.Windows.Media.VisualTreeHelper.GetChildrenCount(dependencyObject);i++) {
				WalkWpf(System.Windows.Media.VisualTreeHelper.GetChild(dependencyObject,i),prefix,listClickables);
			}
		}

		private static void AddItemsWpf(IEnumerable<WpfControls.UI.MenuItem> menuItems,string prefix,List<Clickable> listClickables) {
			foreach(WpfControls.UI.MenuItem menuItem in menuItems.Where(x => x.IsEnabled && x.Visibility==System.Windows.Visibility.Visible)) {
				string text=Clean(menuItem.Header);
				string key=prefix+(prefix.EndsWith(":",StringComparison.Ordinal) ? "" : " > ")+text;
				if(menuItem.Items.Count>0) {
					AddItemsWpf(menuItem.Items.OfType<WpfControls.UI.MenuItem>().ToList(),key,listClickables);
					continue;
				}
				listClickables.Add(new Clickable { Key=key,Text=text,Kind=ClickKind.Button,
					Press=() => menuItem.RaiseEvent(new System.Windows.RoutedEventArgs(System.Windows.Controls.MenuItem.ClickEvent,menuItem)) });
			}
		}

		private static void Raise(object sender,string name,object args) {
			Delegate? handler=Ui.GetField(sender,name) as Delegate;
			try {
				handler?.DynamicInvoke(sender,args);
			}
			catch(System.Reflection.TargetInvocationException ex) when(ex.InnerException!=null) {
				System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(ex.InnerException).Throw();
			}
		}
		#endregion WPF
	}
}
