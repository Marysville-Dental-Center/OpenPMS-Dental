using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using OpenPmsDentalBusiness;

namespace OpenPmsDental {
	interface IDashWidgetField {
		///<summary>Directly sets data required for display, rather than querying the database for this information.</summary>
		void SetData(PatientDashboardDataEventArgs data,SheetField sheetField);

		///<summary>Takes what it shows from what was read for the whole dashboard, and asks the database nothing (READS-CLINICAL). Runs on the dashboard's refresh thread.</summary>
		void RefreshData(DashboardFacts dashboardFacts,SheetField sheetField);

		///<summary>Refreshes the view.  Must be implemented in a way to safely invoke back to the UI thread.</summary>
		void RefreshView();

		void PassLayoutManager(LayoutManagerForms layoutManager);
	}
}
