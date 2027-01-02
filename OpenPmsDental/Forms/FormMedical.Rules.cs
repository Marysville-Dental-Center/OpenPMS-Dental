// PARITY-WEB (docs/specs/parity-web.md, section 5): Decision Support in Medical: the rules that hold now for the patient's active problems, medications and allergies, at any time. Before, a rule showed only as
// something was entered.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using Task=System.Threading.Tasks.Task;

namespace OpenPmsDental {
	public partial class FormMedical {
		///<summary>Left of Save. Null without the EHR features, which the rules are part of.</summary>
		private UI.Button? butRulesNow;

		///<summary>Before the line of the visits' consent, which ends at this button, or at Save without it.</summary>
		private void Rules_Load() {
			if(!PrefC.GetBool(PrefName.ShowFeatureEhr)) {
				return;
			}
			int width=LayoutManager.Scale(120);
			butRulesNow=new UI.Button { Name="butRulesNow",Text=Lan.g(this,"Decision Support"),Anchor=AnchorStyles.Bottom | AnchorStyles.Right,TabIndex=61,
				Bounds=new Rectangle(butSave.Left-LayoutManager.Scale(8)-width,butSave.Top,width,butSave.Height) };
			butRulesNow.Click+=butRulesNow_Click;
			LayoutManager.Add(butRulesNow,butSave.Parent);
		}

		private async void butRulesNow_Click(object? sender,EventArgs e) {
			CDSPermission cdsPermission=_lazyCDSPermission.Value;
			if(!cdsPermission.ShowCDS || !(cdsPermission.ProblemCDS || cdsPermission.MedicationCDS || cdsPermission.AllergyCDS)) {
				MsgBox.Show(this,"You don't have the permission to see decision support. It is given in the setup of CDS Triggers: Show CDS, and Problem, Medication or Allergy.");
				return;
			}
			List<CDSIntervention> listCDSInterventions;
			Patient patient=_patient;
			List<Disease> listDiseases=_listDiseases.ToList();
			List<MedicationPat> listMedicationPats=_listMedicationPats.ToList();
			List<Allergy> listAllergies=_listAllergies.ToList();
			butRulesNow!.Enabled=false;
			try {
				listCDSInterventions=await Task.Run(() => EhrTriggers.GetHoldingNow(Rules_GetObjects(cdsPermission,listDiseases,listMedicationPats,listAllergies),patient));
			}
			catch(Exception ex) {//an async void handler lets nothing through
				ApiLog.Write("PARITY-WEB: the rules that hold now were not read: "+(ex is ApiException apiException ? apiException.ToLogLine() : ex.GetType().Name));
				if(!IsDisposed) {
					MessageBox.Show(this,ex is ApiException ? ex.Message : Lan.g(this,"The rules could not be read."));
				}
				return;
			}
			finally {
				if(!IsDisposed) {
					butRulesNow.Enabled=true;
				}
			}
			if(IsDisposed) {
				return;//closed meanwhile
			}
			if(listCDSInterventions.Count==0) {
				MsgBox.Show(this,"No rule of the practice holds for this patient's active problems, medications and allergies.");
				return;
			}
			using FormCDSIntervention formCDSIntervention=new FormCDSIntervention { ListCDSInterventions=listCDSInterventions };
			formCDSIntervention.ShowIfRequired();
		}

		///<summary>What is active, of the kinds the user may see.</summary>
		private static List<object> Rules_GetObjects(CDSPermission cdsPermission,List<Disease> listDiseases,List<MedicationPat> listMedicationPats,List<Allergy> listAllergies) {
			List<object?> listObjects=new List<object?>();
			if(cdsPermission.ProblemCDS) {
				listObjects.AddRange(listDiseases.Where(x => x.ProbStatus==ProblemStatus.Active).Select(x => DiseaseDefs.GetItem(x.DiseaseDefNum)));
			}
			if(cdsPermission.MedicationCDS) {
				foreach(MedicationPat medicationPat in listMedicationPats.Where(MedicationPats.IsMedActive)) {
					listObjects.Add(medicationPat.MedicationNum>0 ? (object?)Medications.GetMedication(medicationPat.MedicationNum)
						: medicationPat.RxCui>0 ? new RxNorm { RxCui=medicationPat.RxCui.ToString(System.Globalization.CultureInfo.InvariantCulture),Description=medicationPat.MedDescript } : null);//from the electronic prescribing
				}
			}
			if(cdsPermission.AllergyCDS) {
				List<long> listAllergyDefNums=listAllergies.Where(x => x.StatusIsActive).Select(x => x.AllergyDefNum).Distinct().ToList();
				if(listAllergyDefNums.Count>0) {
					listObjects.AddRange(AllergyDefs.GetMultAllergyDefs(listAllergyDefNums));
				}
			}
			return listObjects.Where(x => x!=null).Select(x => x!).ToList();//a definition can be gone
		}
	}
}
