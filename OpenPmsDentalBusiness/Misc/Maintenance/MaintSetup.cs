// Routine maintenance on the OpenPMS API (docs/specs/maintenance-api.md, section 4): what one Save of the item window changes and the audit
// entries it writes, worked out without a window or a database, so the direct mode and the API's one-request save (saveMaintItemSetup) save
// the same thing.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using CodeBase;

namespace OpenPmsDentalBusiness {
	///<summary>One Save of the item window: the item, its whole checklist and field list, whether each list changed, and the audit entries
	///(MaintenanceSetup) to write, in order. Made by MaintSetup.GetPlan; saved by MaintItems.SaveSetup.</summary>
	public sealed class MaintSetupPlan {
		public MaintItem MaintItem=new MaintItem();
		///<summary>The item as it was loaded; null for a new item.</summary>
		public MaintItem? MaintItemOld;
		public List<MaintStep> ListMaintSteps=new List<MaintStep>();
		public List<MaintField> ListMaintFields=new List<MaintField>();
		public bool IsStepsChanged;
		public bool IsFieldsChanged;
		public List<string> ListLogTexts=new List<string>();

		public bool IsNew {
			get { return MaintItemOld==null; }
		}
	}

	public static class MaintSetup {
		///<summary>True when the checklist differs from the one loaded: a step added, removed, moved, reworded, or its picture changed.</summary>
		public static bool AreStepsChanged(List<MaintStep> listMaintSteps,List<MaintStep> listMaintStepsOld) {
			return !listMaintSteps.Select(DescribeStep).SequenceEqual(listMaintStepsOld.Select(DescribeStep));
		}

		private static string DescribeStep(MaintStep maintStep) {
			return maintStep.MaintStepNum+"|"+maintStep.Description+"|"+maintStep.ImageFileName;
		}

		///<summary>Every setting of a result field, in one comparable line (numbers invariant).</summary>
		public static string DescribeField(MaintField maintField) {
			return maintField.MaintFieldNum+"|"+maintField.FieldName+"|"+maintField.FieldType+"|"+maintField.Unit+"|"+maintField.HasMin+"|"
				+maintField.ValueMin.ToStringNetFx(CultureInfo.InvariantCulture)+"|"+maintField.HasMax+"|"+maintField.ValueMax.ToStringNetFx(CultureInfo.InvariantCulture)+"|"+maintField.IsRequired+"|"
				+maintField.FailingAnswer;
		}

		///<summary>True when the field list differs from the one loaded.</summary>
		public static bool AreFieldsChanged(List<MaintField> listMaintFields,List<MaintField> listMaintFieldsOld) {
			return !listMaintFields.Select(DescribeField).SequenceEqual(listMaintFieldsOld.Select(DescribeField));
		}

		///<summary>The plan of one Save. A new item (maintItemOld null) is logged as added, then as hidden when it is; an edited item gets one entry
		///naming what changed (its settings, "checklist" with the step pictures that changed, "result fields"), when anything did, then a separate
		///entry when it was hidden or shown again. The texts are English, as every maintenance audit text (MaintAudit).</summary>
		public static MaintSetupPlan GetPlan(MaintItem maintItem,MaintItem? maintItemOld,List<MaintStep> listMaintSteps,List<MaintStep> listMaintStepsOld,
			List<MaintField> listMaintFields,List<MaintField> listMaintFieldsOld)
		{
			MaintSetupPlan maintSetupPlan=new MaintSetupPlan {
				MaintItem=maintItem,
				MaintItemOld=maintItemOld,
				ListMaintSteps=listMaintSteps,
				ListMaintFields=listMaintFields,
			};
			if(maintItemOld==null) {
				maintSetupPlan.IsStepsChanged=true;
				maintSetupPlan.IsFieldsChanged=true;
				maintSetupPlan.ListLogTexts.Add(MaintAudit.GetTextAdded(maintItem));
				if(maintItem.IsHidden) {
					maintSetupPlan.ListLogTexts.Add(MaintAudit.GetTextHidden(maintItem,true));
				}
				return maintSetupPlan;
			}
			maintSetupPlan.IsStepsChanged=AreStepsChanged(listMaintSteps,listMaintStepsOld);
			maintSetupPlan.IsFieldsChanged=AreFieldsChanged(listMaintFields,listMaintFieldsOld);
			MaintItem maintItemCompare=maintItem.Copy();
			maintItemCompare.IsHidden=maintItemOld.IsHidden;//Hiding is logged on its own.
			List<string> listChanges=new List<string>();
			string changes=MaintItems.DescribeChanges(maintItemCompare,maintItemOld);
			if(changes!="") {
				listChanges.Add(changes);
			}
			List<string> listPictureChanges=MaintAudit.GetStepPictureChanges(listMaintStepsOld,listMaintSteps);
			bool isOnlyPictures=listMaintSteps.Select(x => x.MaintStepNum+"|"+x.Description)
				.SequenceEqual(listMaintStepsOld.Select(x => x.MaintStepNum+"|"+x.Description));
			if(isOnlyPictures) {
				listChanges.AddRange(listPictureChanges);
			}
			else if(maintSetupPlan.IsStepsChanged) {
				listChanges.Add("checklist");
				listChanges.AddRange(listPictureChanges);
			}
			if(maintSetupPlan.IsFieldsChanged) {
				listChanges.Add("result fields");
			}
			if(listChanges.Count>0) {
				maintSetupPlan.ListLogTexts.Add(MaintAudit.GetTextEdited(maintItem,string.Join(", ",listChanges)));
			}
			if(maintItem.IsHidden!=maintItemOld.IsHidden) {
				maintSetupPlan.ListLogTexts.Add(MaintAudit.GetTextHidden(maintItem,maintItem.IsHidden));
			}
			return maintSetupPlan;
		}
	}
}
