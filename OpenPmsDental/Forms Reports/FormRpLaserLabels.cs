// Laser Labels:
// Patient,Insurance Company,Custom,Birthday
//
// By Bill MacWilliams     Kapricorn Systems Inc.
//
//
// Code is broken up into Common section and a section for each Tab
//
// Some code is copied from other sections of OpenPmsDental
//
// Report was designed in response to Client requests for more types of sheet labels
// with more selection choices.
//
// Last modification Date: 12/29/2007
//



using System;
using System.Collections;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Text;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.ReportsArea;
using OpenPmsDental.UI;
using System.Drawing.Printing;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.Win32;
using CodeBase;
using DataConnectionBase;
using PatientsForLabelsItemsItem=OpenPmsDentalBusiness.Api.PatientsForLabelsItemsItem;
using PatientsForLabelsQuery=OpenPmsDentalBusiness.Api.PatientsForLabelsQuery;

namespace OpenPmsDental {
	public partial class FormRpLaserLabels:FormODBase {
		private DataTable AddrTable;
		private DataTable RptAddrTable;
		private int pagesPrinted;
		private int labelsPrinted;
		private int insRange;
		private string[] colName = new string[20];
		private int iLabelStart=0;
		private System.Windows.Forms.PictureBox[] picLabel = new System.Windows.Forms.PictureBox[30];
		private List<Provider> _listProviders;

		public FormRpLaserLabels() {
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
		}

		//
		// Load initial data for providers and patient status
		//
		private void FormLaserLabels_Load(object sender,System.EventArgs e) {
			_listProviders=Providers.GetDeepCopy(true);
			listProviders.Items.AddList(_listProviders,x => x.GetLongDesc());
			if(listProviders.Items.Count>0) {
				listProviders.SelectedIndex=0;
			}
			checkAllProviders.Checked=true;
			listProviders.Visible=false;
			//If you change listStatus, be sure the change is reflected in BuildPatStatList.
			listStatus.Items.Add(Lan.g("enumPatientStatus","Patient"));
			listStatus.Items.Add(Lan.g("enumPatientStatus","NonPatient"));
			listStatus.Items.Add(Lan.g("enumPatientStatus","Inactive"));
			listStatus.Items.Add(Lan.g("enumPatientStatus","Archived"));
			listStatus.Items.Add(Lan.g("enumPatientStatus","Deceased"));
			listStatus.Items.Add(Lan.g("enumPatientStatus","Prospective"));
			displayLabels(iLabelStart);
			SetNextMonth();
		}

		//
		//Common Area for All Tabs in Laser Labels Report
		//

		private void butOK_Click(object sender,EventArgs e) {
			string patStat;
			string command;
			switch(tabLabelSetup.SelectedIndex) {
				//
				// Patient Tab Fill Address Table with selected information
				//
				case 0:
					if(!checkActiveOnly.Checked && listStatus.SelectedIndices.Count==0) {
						MsgBox.Show(this,"At least one patient status must be selected.");
						return;
					}
					if(!checkAllProviders.Checked && listProviders.SelectedIndices.Count==0) {
						MsgBox.Show(this,"At least one provider must be selected.");
						return;
					}
					if(ReportLists.IsByApi("LaserLabels")) {
						if(textEndName.Text=="") {//no name is up to it
							ShowPatientLabels(new List<PatientsForLabelsItemsItem>());
							return;
						}
						ReadPatientLabels(new PatientsForLabelsQuery {
							PatStatuses=GetPatStatuses(checkActiveOnly.Checked).ConvertAll(x => x.ToString()),
							NameFrom=textStartName.Text,
							NameTo=textEndName.Text,
							ByFamily=checkGroupByFamily.Checked,
							PriProvNums=checkAllProviders.Checked ? null : listProviders.SelectedIndices.Select(x => _listProviders[x].ProvNum).ToList()
						});
						return;
					}
					string whereProv;//used as the provider portion of the where clauses.
					//each whereProv needs to be set up separately for each query
					whereProv="patient.PriProv in (";
					for(int i=0;i<listProviders.SelectedIndices.Count;i++) {
						if(i>0) {
							whereProv += ",";
						}
						whereProv += "'" + POut.Long(_listProviders[listProviders.SelectedIndices[i]].ProvNum) + "'";
					}
					whereProv += ") ";
					patStat = BuildPatStatList(checkActiveOnly.Checked);
					command = SetPatientBaseSelect();
					if(checkGroupByFamily.Checked) {
						command+=" INNER JOIN patient familymembers on familymembers.Guarantor=patient.Guarantor AND "+patStat.Replace("patient.","familymembers.");
						command+=" WHERE CONCAT(CONCAT(CONCAT(CONCAT(familymembers.LName,', '),familymembers.FName),' '),familymembers.MiddleI) >= ";
					}
					else {
						command+=" WHERE CONCAT(CONCAT(CONCAT(CONCAT(patient.LName,', '),patient.FName),' '),patient.MiddleI) >= ";
					}
					command+="'"+POut.String(textStartName.Text)+"'";
					if(checkGroupByFamily.Checked) {
						command+=" AND CONCAT(CONCAT(CONCAT(CONCAT(familymembers.LName,', '),familymembers.FName),' '),familymembers.MiddleI) <= ";
					}
					else {
						command+=" AND CONCAT(CONCAT(CONCAT(CONCAT(patient.LName,', '),patient.FName),' '),patient.MiddleI) <= ";
					}
					command+="'"+POut.String(textEndName.Text)+"'";
					if(checkGroupByFamily.Checked) {
						command+=" AND patient.Guarantor=patient.PatNum";
					}
					else {
						command+=" AND "+patStat;
					}
					if(!checkAllProviders.Checked) {//"All providers" also counts the hidden ones and patients without one.
						command+=" AND " + whereProv;
					}
					if(checkGroupByFamily.Checked) {
						command+=" GROUP BY patient.Guarantor ";
					}
					command+=" ORDER BY CONCAT(CONCAT(CONCAT(CONCAT(patient.LName,', '),patient.FName),' '),patient.MiddleI)";
					buildLabelTable(command);
					break;
				//
				// Insurance Company Builder
				//
				case 1:
					if(radioButSingle.Checked == true) {
						if(labInsCoStartAddr.Text=="") {
							MsgBox.Show(this,"Please use the selection button first.");
							return;
						}
						RptAddrTable=GetCarriers(textInsCoStart.Text+labInsCoStartAddr.Text);
						if(RptAddrTable.Rows.Count==0) {
							MsgBox.Show(this,"No matching carriers found.");
							return;
						}
						AddrTable = RptAddrTable.Clone();
						int numLabels=(int)numericInsCoSingle.Value;
						for(int i=0;i<numLabels;i++) {
							AddrTable.ImportRow(RptAddrTable.Rows[0]);
						}
						buildLabels();
					}
					else {
						AddrTable=GetCarriers(textInsCoStart.Text+labInsCoStartAddr.Text,textInsCoEnd.Text+labInsCoEndAddr.Text);
						buildLabels();
					}
					break;

				//
				// Custom Label Builder
				//
				case 2:
					DataTable CusTable = new DataTable("CustomTable");
					DataColumn CusCol = new DataColumn();
					CusCol = new DataColumn("Name",typeof(System.String));
					CusTable.Columns.Add(CusCol);
					CusCol = new DataColumn("Address",typeof(System.String));
					CusTable.Columns.Add(CusCol);
					CusCol = new DataColumn("Address2",typeof(System.String));
					CusTable.Columns.Add(CusCol);
					CusCol = new DataColumn("City",typeof(System.String));
					CusTable.Columns.Add(CusCol);
					CusCol = new DataColumn("State",typeof(System.String));
					CusTable.Columns.Add(CusCol);
					CusCol = new DataColumn("Zip",typeof(System.String));
					CusTable.Columns.Add(CusCol);
					string tmpString="";
					for(int i=0;i<listCusNames.Items.Count;i++) {
						tmpString=listCusNames.Items.GetTextShowingAt(i);
						string[] split=tmpString.Split(new char[] { '>' });
						int numLabels=Convert.ToInt32(split[6]);
						for(int j=0;j<numLabels;j++) {
							DataRow CusRow=CusTable.NewRow();
							for(int k=0;k<6;k++) {
								CusRow[k]=split[k].TrimStart(new char[] { ' ' });
							}
							CusTable.Rows.Add(CusRow);
						}
					}
					AddrTable = CusTable.Copy();
					buildLabels();
					break;
				//
				//Birthday Labels Builder
				//
				case 3:
					if(!checkBirthdayActive.Checked && listStatus.SelectedIndices.Count==0) {
						MsgBox.Show(this,"At least one patient status must be selected.");
						return;
					}
					DateTime dateBirthdayFrom = PIn.Date(textBirthdayFrom.Text);
					DateTime dateBirthdayTo = PIn.Date(textBirthdayTo.Text);
					if(dateBirthdayTo < dateBirthdayFrom) {
						MsgBox.Show(this,"To date cannot be before From date.");
						return;
					}
					if(ReportLists.IsByApi("LaserLabels")) {
						ReadPatientLabels(new PatientsForLabelsQuery {
							PatStatuses=GetPatStatuses(checkBirthdayActive.Checked).ConvertAll(x => x.ToString()),
							BirthdayFrom=dateBirthdayFrom.ToString("MM-dd",CultureInfo.InvariantCulture),
							BirthdayTo=dateBirthdayTo.ToString("MM-dd",CultureInfo.InvariantCulture)
						});
						return;
					}
					patStat = BuildPatStatList(checkBirthdayActive.Checked);
					command = SetPatientBaseSelect();
					command += "WHERE " + RpBirthday.GetSqlHasBirthday(dateBirthdayFrom,dateBirthdayTo) + " AND " + patStat + " ORDER BY LName,FName";
					buildLabelTable(command);
					break;
				default:
					break;
			}
		}

		///<summary>The carriers from one name with its address to another, both included, or those with one name and address when there is no end.</summary>
		public static string GetQueryCarriers(string nameAddrStart,string nameAddrEnd=null) {
			string nameAddr=DbHelper.Concat("carrier.CarrierName","carrier.Address");
			string command="SELECT carrier.CarrierName,carrier.Address,carrier.Address2,carrier.City,carrier.State,carrier.Zip FROM carrier WHERE "+nameAddr;
			if(nameAddrEnd==null) {
				return command+"='"+POut.String(nameAddrStart)+"'";
			}
			return command+">='"+POut.String(nameAddrStart)+"' AND "+nameAddr+"<='"+POut.String(nameAddrEnd)+"' ORDER BY "+nameAddr+",carrier.City";
		}

		///<summary>As GetQueryCarriers. Read through the OpenPMS API (RD-8) they come from the list of carriers in memory: names are compared without regard to capital letters.</summary>
		private static DataTable GetCarriers(string nameAddrStart,string nameAddrEnd=null) {
			if(!ReportLists.IsByApi("LaserLabels")) {
				return Reports.GetTable(GetQueryCarriers(nameAddrStart,nameAddrEnd));
			}
			string from=ToSortText(nameAddrStart);
			string to=ToSortText(nameAddrEnd??nameAddrStart);
			List<Carrier> listCarriers=Carriers.GetWhere(x => string.CompareOrdinal(ToSortText(x.CarrierName+x.Address),from)>=0 && string.CompareOrdinal(ToSortText(x.CarrierName+x.Address),to)<=0)
				.OrderBy(x => ToSortText(x.CarrierName+x.Address),StringComparer.Ordinal).ThenBy(x => ToSortText(x.City),StringComparer.Ordinal).ToList();
			return ReportAnswerL.ToTable(listCarriers,typeof(string),new (string,Func<Carrier,object>)[] { ("CarrierName",x => x.CarrierName),("Address",x => x.Address),("Address2",x => x.Address2),
				("City",x => x.City),("State",x => x.State),("Zip",x => x.Zip) });
		}

		private static string ToSortText(string text) {
			return text.TrimEnd().ToUpperInvariant();
		}

		private void ReadPatientLabels(PatientsForLabelsQuery patientsForLabelsQuery) {
			List<PatientsForLabelsItemsItem> listItems=ReportRunL.Read("LaserLabels",x => ReportLists.GetPatientsForLabels(patientsForLabelsQuery,x));
			if(listItems!=null) {
				ShowPatientLabels(listItems);
			}
		}

		private void ShowPatientLabels(List<PatientsForLabelsItemsItem> listItems) {
			AddrTable=ReportAnswerL.ToTable(listItems,typeof(string),new (string,Func<PatientsForLabelsItemsItem,object>)[] { ("LName",x => x.LName),("FName",x => x.FName),("MiddleI",x => x.MiddleI),
				("Address",x => x.Address),("Address2",x => x.Address2),("City",x => x.City),("State",x => x.State),("Zip",x => x.Zip) });
			buildLabels();
		}

		private static string SetPatientBaseSelect() {
			string command;
			command = "SELECT patient.LName,patient.FName,patient.MiddleI,patient.Preferred,"//0-3
                + "patient.Address,patient.Address2,patient.City,patient.State,patient.Zip, "//4-9
                + "patient.Guarantor,"//10
                + "'' FamList ";//placeholder column: 11 for patient names and dates. If empty, then only single patient will print
			if(DataConnection.DBtype == DatabaseType.Oracle) {
				command += ",CASE WHEN patient.PatNum=patient.Guarantor THEN 1 ELSE 0 END AS isguarantor ";
			}
			command += "FROM patient ";
			return command;
		}

		///<summary>The statuses that are chosen in the list, or Patient alone.</summary>
		private List<PatientStatus> GetPatStatuses(bool isActiveOnly) {
			if(isActiveOnly) {
				listStatus.SetAll(false);
				listStatus.SetSelected(0);
			}
			PatientStatus[] arrayStatuses=new[] { PatientStatus.Patient,PatientStatus.NonPatient,PatientStatus.Inactive,PatientStatus.Archived,PatientStatus.Deceased,PatientStatus.Prospective };//as FormLaserLabels_Load lists them
			return listStatus.SelectedIndices.Select(x => arrayStatuses[x]).ToList();
		}

		private string BuildPatStatList(bool Active) {
			string patStat="patient.patStatus in ("+string.Join(",",GetPatStatuses(Active).Select(x => (int)x));// used as the Patient Status portion
			patStat += ") "+Clinics.GetAndInClinics("patient.ClinicNum",Clinics.GetClinicNumsOfAll(Security.CurUser));
			return patStat;
		}
		private void buildLabelTable(string getData) {
			AddrTable = Reports.GetTable(getData);
			buildLabels();
		}

		private void addBlankLabels() {
			int i = 0;
			int cnt = 0;
			string valType = "";
			while(cnt < iLabelStart) {
				DataRow AddrRow = AddrTable.NewRow();
				foreach(DataColumn col in AddrTable.Columns) {
					colName[i] = col.ColumnName;
					valType = col.DataType.ToString();
					switch(valType) {
						case "System.String":
							AddrRow[colName[i]] = " ";
							break;
						default:
							AddrRow[colName[i]] = 0;
							break;
					}
					i += 1;
				}
				AddrTable.Rows.InsertAt(AddrRow,0);
				cnt += 1;
				i = 0;
			}
		}

		private void buildLabels() {
			if(AddrTable.Rows.Count > 0) {
				if(iLabelStart > 0) {
					addBlankLabels();
				}
				pagesPrinted = 0;
				labelsPrinted = 0;
				PrinterL.TryPreview(pdLabels_PrintPage,
					PrintedItem.Of(PrintedKind.LaserLabels),
					PrintSituation.LabelSheet,
					new Margins(0,0,0,0),
					PrintoutOrigin.AtMargin,
					totalPages:(int)Math.Ceiling((double)AddrTable.Rows.Count/30)
				);
			}
			else {
				MessageBox.Show("No Labels to Print for Selected Criteria");
			}
		}
		private void pdLabels_PrintPage(object sender,PrintPageEventArgs ev) {
			int totalPages = (int)Math.Ceiling((double)AddrTable.Rows.Count / 30);
			Graphics g = ev.Graphics;
			float yPos = 75;
			float xPos = 50;
			string text = "";
			while(yPos < 1000 && labelsPrinted < AddrTable.Rows.Count) {
				switch(tabLabelSetup.SelectedIndex) {
					case 0:
					case 3:
						text = AddrTable.Rows[labelsPrinted]["FName"].ToString() + " "
                        + AddrTable.Rows[labelsPrinted]["MiddleI"].ToString() + " "
                        + AddrTable.Rows[labelsPrinted]["LName"].ToString() + "\r\n";
						break;
					case 1:
						text = AddrTable.Rows[labelsPrinted]["CarrierName"].ToString() + "\r\n";
						break;
					case 2:
						text = AddrTable.Rows[labelsPrinted]["Name"].ToString() + "\r\n";
						break;
					default:
						return;
				}
				text += AddrTable.Rows[labelsPrinted]["Address"].ToString() + "\r\n";
				if(AddrTable.Rows[labelsPrinted]["Address2"].ToString() != "") {
					text += AddrTable.Rows[labelsPrinted]["Address2"].ToString() + "\r\n";
				}
				text += AddrTable.Rows[labelsPrinted]["City"].ToString();
				if(text.Trim().Length > 0) {
					text += ", ";
				}
				text += AddrTable.Rows[labelsPrinted]["State"].ToString() + "   "
                    + AddrTable.Rows[labelsPrinted]["Zip"].ToString() + "\r\n";
				Rectangle rect=new Rectangle((int)xPos,(int)yPos,275,100);
				PrinterL.FitText(text,new Font(FontFamily.GenericSansSerif,11),Brushes.Black,rect,new StringFormat(),g);
				//reposition for next label
				xPos += 275;
				if(xPos > 850) {//drop a line
					xPos = 50;
					yPos += 100;
				}
				labelsPrinted++;
			}
			pagesPrinted++;
			if(pagesPrinted == totalPages) {
				ev.HasMorePages = false;
				pagesPrinted = 0;//because it has to print again from the print preview
				labelsPrinted = 0;
			}
			else {
				ev.HasMorePages = true;
			}
			g.Dispose();
		}
		//
		// Build Label Display and Add Click to each Label
		//
		private void displayLabels(int istartingpoint) {
			int x = 0;
			int y = 3;
			int cnt = 0;
			for(int i = 0;i < 10;i++) {
				for(int j = 0;j < 3;j++) {
					if(j == 0) x = 4;
					if(j == 1) x = 60;
					if(j == 2) x = 116;
					picLabel[cnt] = new System.Windows.Forms.PictureBox();
					picLabel[cnt].Location = new Point(x,y);
					picLabel[cnt].Size = new Size(51,17);
					picLabel[cnt].SizeMode = PictureBoxSizeMode.StretchImage;
					picLabel[cnt].Click += new EventHandler(clickLabel);
					picLabel[cnt].Tag = cnt.ToString();
					if(cnt < istartingpoint) {
						picLabel[cnt].Image = OpenPmsDental.UI.IconLibrary.GetBitmap(OpenPmsDental.UI.EnumIcons.DeleteX,51,17);
					}
					else {
						picLabel[cnt].Image = OpenPmsDental.UI.IconLibrary.GetBitmap(OpenPmsDental.UI.EnumIcons.Label,51,17);
					}
					LayoutManager.Add(picLabel[cnt],panLabels);
					cnt += 1;
				}
				y += 23;
			}
		}
		private void clickLabel(Object sender,EventArgs e) {
			System.Windows.Forms.PictureBox theLabel = (System.Windows.Forms.PictureBox)sender;
			iLabelStart = Convert.ToInt32(theLabel.Tag);
			for(int i=0;i<30;i++) {
				panLabels.Controls.Remove(picLabel[i]);
			}
			displayLabels(iLabelStart);
		}

		//
		//Add Patient Status List to Current Tab
		//
		private void displayPatStatus(int disTabIdx) {
			listStatus.Location = new System.Drawing.Point(12,190);
			listStatus.Name = "listStatus";
			listStatus.SelectionMode = OpenPmsDental.UI.SelectionMode.MultiExtended;
			listStatus.Size = new System.Drawing.Size(125,108);
			listStatus.TabIndex = 13;
			listStatus.Visible = true;
			switch(disTabIdx) {
				case 0:
					tabPage1.Controls.Add(listStatus);
					break;
				case 3:
					tabBirthday.Controls.Add(listStatus);
					break;
				default:
					break;
			}
		}
		//
		//Patient Tab
		//
		private void checkActiveOnly_CheckedChanged(object sender,EventArgs e) {
			displayPatStatus(tabLabelSetup.SelectedIndex);
			if(checkActiveOnly.Checked) {
				listStatus.Visible=false;
			}
			else {
				listStatus.Visible=true;
			}
		}
		private void checkAllProviders_CheckedChanged(object sender,EventArgs e) {
			if(checkAllProviders.Checked) {
				listProviders.Visible=false;
			}
			else {
				listProviders.Visible=true;
			}
		}

		private void butStartName_Click(object sender,EventArgs e) {
			FrmPatientSelect frmPatientSelect = new FrmPatientSelect();
			frmPatientSelect.ShowDialog();
			if(frmPatientSelect.IsDialogCancel) {
				return;
			}
			textStartName.Text=Patients.GetPat(frmPatientSelect.PatNumSelected).GetNameLFnoPref();
		}

		private void butEndName_Click(object sender,EventArgs e) {
			FrmPatientSelect frmPatientSelect = new FrmPatientSelect();
			frmPatientSelect.ShowDialog();
			if(frmPatientSelect.IsDialogCancel) {
				return;
			}
			textEndName.Text=Patients.GetPat(frmPatientSelect.PatNumSelected).GetNameLFnoPref();
			if(String.Compare(textStartName.Text,textEndName.Text)==1) {
				textEndName.Text = textStartName.Text.ToString();

			}
		}
		//
		//Insurance Company Tab
		//
		private void radioButSingle_CheckedChanged(object sender,EventArgs e) {
			labInsCoStart.Visible = true;
			labInsCoEnd.Visible = false;
			labInsCoSingle.Visible = true;
			textInsCoStart.Visible = true;
			textInsCoEnd.Visible = false;
			butInsCoEnd.Visible = false;
			numericInsCoSingle.Visible = true;
			insRange = 0;
		}

		private void radioButRange_CheckedChanged(object sender,EventArgs e) {
			labInsCoStart.Visible = true;
			labInsCoEnd.Visible = true;
			labInsCoSingle.Visible = false;
			textInsCoStart.Visible = true;
			textInsCoEnd.Visible = true;
			numericInsCoSingle.Visible = false;
			insRange = 1;
			butInsCoEnd.Visible = true;
		}

		private string FillFromInsCoList(long carrierNum) {
			Carrier carrier = Carriers.GetCarrier(carrierNum);
			if(insRange == 0) {
				textInsCoStart.Text = carrier.CarrierName;
				labInsCoStartAddr.Text = carrier.Address;
			}
			else {
				textInsCoEnd.Text = carrier.CarrierName;
				labInsCoEndAddr.Text = carrier.Address;
			}
			return (carrier.CarrierName);
		}
		private void textInsCoStart_Click(object sender,EventArgs e) {
			//insRange = 0;
		}
		private void textInsCoEnd_Click(object sender,EventArgs e) {
			//insRange = 1;
		}

		private void butInsCo_Click(object sender,EventArgs e) {
			FrmInsPlanSelect frmInsPlanSelect = new FrmInsPlanSelect();
			frmInsPlanSelect.ShowDialog();
			if(!frmInsPlanSelect.IsDialogOK) {
				return;
			}
			insRange=0;
			if(sender==butInsCoEnd) {
				insRange=1;
			}
			FillFromInsCoList(frmInsPlanSelect.InsPlanSelected.CarrierNum);
		}
		//
		//Custom Tab
		//
		private void butCusAdd_Click(object sender,EventArgs e) {
			string cusLabelFormat = "";
			cusLabelFormat = textCusName.Text + ">  " + textCusAddr1.Text + ">  " + textCusAddr2.Text + ">  " + textCusCity.Text + ">  " + textCusState.Text + ">  " + textCusZip.Text + ">  " + numericCusCount.Value;
			listCusNames.Items.Add(cusLabelFormat);
			textCusName.Text = "";
			textCusAddr1.Text = "";
			textCusAddr2.Text = "";
			textCusCity.Text = "";
			textCusState.Text = "";
			textCusZip.Text = "";
			numericCusCount.Value = 1;
		}

		private void butCusRemove_Click(object sender,EventArgs e) {
			if(listCusNames.SelectedIndex==-1) {
				MsgBox.Show(this,"At least one name must be selected.");
				return;
			}
			listCusNames.Items.RemoveAt(listCusNames.SelectedIndex);
			butCusRemove.Visible=false;
		}

		private void listCusNames_SelectedIndexChanged(object sender,EventArgs e) {
			butCusRemove.Visible=true;
		}
		//
		//Birthday Tab
		//
		private void checkBirthdayActive_CheckedChanged(object sender,EventArgs e) {
			displayPatStatus(tabLabelSetup.SelectedIndex);
			if(checkBirthdayActive.Checked) {
				listStatus.Visible=false;
			}
			else {
				listStatus.Visible=true;
			}
		}
		private void butBirthdayLeft_Click(object sender,EventArgs e) {
			DateTime dateFrom=PIn.Date(textBirthdayFrom.Text);
			if(dateFrom.Year < 1880) {
				MsgBox.Show(this,"Please fix the From date first.");
				return;
			}
			DateTime dateTo=PIn.Date(textBirthdayTo.Text);
			bool toLastDay=false;
			if(CultureInfo.CurrentCulture.Calendar.GetDaysInMonth(dateTo.Year,dateTo.Month)==dateTo.Day) {
				toLastDay=true;
			}
			textBirthdayFrom.Text=dateFrom.AddMonths(-1).ToString(Lan.g(this,"MM/dd"));
			textBirthdayTo.Text=dateTo.AddMonths(-1).ToString(Lan.g(this,"MM/dd"));
			if(toLastDay) {
				dateTo=PIn.Date(textBirthdayTo.Text);
				textBirthdayTo.Text=new DateTime(dateTo.Year,dateTo.Month,
					CultureInfo.CurrentCulture.Calendar.GetDaysInMonth(dateTo.Year,dateTo.Month))
					.ToString(Lan.g(this,"MM/dd"));
			}
		}

		private void butBirthdayRight_Click(object sender,EventArgs e) {
			DateTime dateFrom=PIn.Date(textBirthdayFrom.Text);
			DateTime dateTo=PIn.Date(textBirthdayTo.Text);
			textBirthdayFrom.Text=dateFrom.AddMonths(-1).ToShortDateString();
			textBirthdayTo.Text=dateTo.AddMonths(-1).ToShortDateString();
			bool toLastDay=false;
			if(CultureInfo.CurrentCulture.Calendar.GetDaysInMonth(dateTo.Year,dateTo.Month)==dateTo.Day) {
				toLastDay=true;
			}
			textBirthdayFrom.Text=dateFrom.AddMonths(1).ToString(Lan.g(this,"MM/dd"));
			textBirthdayTo.Text=dateTo.AddMonths(1).ToString(Lan.g(this,"MM/dd"));
			if(toLastDay) {
				dateTo=PIn.Date(textBirthdayTo.Text);
				textBirthdayTo.Text=new DateTime(dateTo.Year,dateTo.Month,
					CultureInfo.CurrentCulture.Calendar.GetDaysInMonth(dateTo.Year,dateTo.Month))
					.ToString(Lan.g(this,"MM/dd"));
			}
		}
		private void SetNextMonth() {
			textBirthdayFrom.Text
                = new DateTime(DateTime.Today.AddMonths(1).Year,DateTime.Today.AddMonths(1).Month,1)
					.ToString(Lan.g(this,"MM/dd"));
			textBirthdayTo.Text
                = new DateTime(DateTime.Today.AddMonths(2).Year,DateTime.Today.AddMonths(2).Month,1).AddDays(-1)
					.ToString(Lan.g(this,"MM/dd"));
		}

		private void butBirthdayMonth_Click(object sender,EventArgs e) {
			SetNextMonth();
		}

	}
}