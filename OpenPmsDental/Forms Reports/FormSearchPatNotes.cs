using System;
using System.Drawing;
using System.Collections;
using System.ComponentModel;
using System.Windows.Forms;
using System.Text;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.ReportsArea;
namespace OpenPmsDental
{
	/// <summary>
	/// Summary description for FormSearchPatNotes.
	/// </summary>
	public partial class FormSearchPatNotes : FormODBase {

		public FormSearchPatNotes()
		{
			InitializeComponent();
			InitializeLayoutManager();
			//
			// TODO: Add any constructor code after InitializeComponent call
			//
		}

		private void butOK_Click(object sender, System.EventArgs e)
		{
			if(ReportRuns.IsByApi("PatientNotes")) {
				RawReportL.ShowPatientNotes(textPharse.Text);
				return;
			}
			ReportSimpleGrid report=new ReportSimpleGrid();
			report.Query=GetQuery(textPharse.Text);
			using FormQuery FormQuery2=new FormQuery(report);
			FormQuery2.IsReport=false;
			FormQuery2.SubmitQuery();
			FormQuery2.textQuery.Text=report.Query;
			FormQuery2.ShowDialog();
		}

		///<summary>The query for the patients whose notes contain the text. % and _ in the text stand for any text and any character.</summary>
		public static string GetQuery(string text) {
			string phrase=POut.String(text.Replace("\t","").Replace("\n",""));
			StringBuilder sbSQL = new StringBuilder();
			sbSQL.AppendFormat("SELECT LName,FName,Preferred,PatStatus,Gender,Birthdate,Address,Address2,City,State,zip,HmPhone,Wkphone,",phrase);                                
			sbSQL.AppendFormat("WirelessPhone,Guarantor,PriProv,AddrNote,FamFinUrgNote,MedUrgNote,ApptModNote,DateFirstVisit",phrase);
            sbSQL.AppendFormat(" FROM patient WHERE (AddrNote LIKE '%{0}%' ", phrase);
            sbSQL.AppendFormat("or FamFinUrgNote LIKE '%{0}%' ",phrase);
			sbSQL.AppendFormat("or MedUrgNote LIKE '%{0}%' ",phrase);
			sbSQL.AppendFormat("or ApptModNote LIKE '%{0}%' ",phrase);
			sbSQL.AppendFormat("or EmploymentNote LIKE '%{0}%') ",phrase);
			sbSQL.Append(Clinics.GetAndInClinics("patient.ClinicNum",Clinics.GetClinicNumsOfAll(Security.CurUser)));
			return sbSQL.ToString();
		}

		private void textPharse_TextChanged(object sender, System.EventArgs e)
		{
			if(textPharse.Text.Trim().Length > 0)
				butOK.Enabled=true;
			else
				butOK.Enabled = false;
		}

		private void FormSearchPatNotes_Load(object sender,EventArgs e) {

		}

	}
}
