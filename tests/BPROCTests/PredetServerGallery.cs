// The gallery of the Predet column where the practice's server sends the ticked predeterminations (docs/specs/predetermination-decision.md): the cell in each state of the server's sending, with its hover text beside it, and
// the message after the save of an eForm that says what waits. Opt-in: OPMS_PREDET_SERVER_GALLERY names the folder. No database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.PatientsArea;
using OpenPmsDentalBusiness.Api.Workflow;
using OpenPmsDentalBusiness.Api;

namespace BPROCTests {
	[TestClass]
	public class PredetServerGallery {
		private const string VARIABLE_FOLDER="OPMS_PREDET_SERVER_GALLERY";

		///<summary>A window gets its client area with its layout, which each real one sets up in its constructor.</summary>
		private sealed class ColumnWindow:FormODBase {
			public ColumnWindow(GridOD gridOD) {
				ClientSize=new Size(900,260);
				Controls.Add(gridOD);
				InitializeLayoutManager();
			}
		}

		[TestMethod]
		public void Gallery_PredetColumn_AndTheMessageAfterASave() {
			string folder=Environment.GetEnvironmentVariable(VARIABLE_FOLDER)??"";
			if(folder=="") {
				Assert.Inconclusive("Opt-in: "+VARIABLE_FOLDER+" names the folder for the pictures.");
			}
			Directory.CreateDirectory(folder);
			ProcDb.Begin();
			WorkflowPredetermination workflowPredetermination=new WorkflowPredetermination { PatNum=4,ProcNum=11,State=PredetLogic.STATE_WAITING,Decision=PredetLogic.DECISION_YES };
			CultureInfo cultureInfo=CultureInfo.GetCultureInfo("en-US");
			WindowRig.Run(() => {
				foreach(int percent in new[] { 100,150 }) {
					GridOD gridOD=new GridOD { Name="gridMain",Title="Procedures",Bounds=new Rectangle(8,8,880,240) };
					using ColumnWindow columnWindow=new ColumnWindow(gridOD);
					gridOD.BeginUpdate();
					gridOD.Columns.Add(new GridColumn("Who sends",190));
					gridOD.Columns.Add(new GridColumn("Predet",92,System.Windows.Forms.HorizontalAlignment.Center));
					gridOD.Columns.Add(new GridColumn("The hover text",560));
					foreach((string who,bool isServer,string? serverSending) in new (string,bool,string?)[] { ("Open PMS",false,null),("The practice's server",true,PredetServerSending.On),
						("The server, turned off",true,PredetServerSending.Paused),("The server, failing",true,PredetServerSending.Failing) })
					{
						PredetCell predetCell=PredetLogic.GetCell(true,workflowPredetermination,cultureInfo,isSentByServer:isServer,serverSending:serverSending);
						GridRow gridRow=new GridRow();
						gridRow.Cells.Add(who);
						gridRow.Cells.Add(predetCell.Text);
						gridRow.Cells.Add(predetCell.ToolTip);
						gridOD.ListGridRows.Add(gridRow);
					}
					gridOD.EndUpdate();
					ReconcileGallery.Draw(columnWindow,Path.Combine(folder,"predet-column-"+percent+".png"),percent);
				}
			});
			List<EFormField> listEFormFields=new List<EFormField> { new EFormField { EFormFieldNum=1,DbLink="HmPhone" },new EFormField { EFormFieldNum=2,DbLink="allergiesOther" },new EFormField { EFormFieldNum=3,DbLink="problemsOther" } };
			File.WriteAllText(Path.Combine(folder,"message-after-save.txt"),EFormImport.GetNotImportedMessage(EFormImport.GetTextsOfWaits(new List<PatientFormWaiting> {
				new PatientFormWaiting { EFormFieldNum=1,Reason="would_overwrite" },new PatientFormWaiting { EFormFieldNum=2,Reason="not_in_list",Name="Sample pollen",AllergyNum=7 },
				new PatientFormWaiting { EFormFieldNum=3,Reason="newer_in_chart",Name="Example vertigo",DiseaseNum=8 } },listEFormFields)));
		}
	}
}
