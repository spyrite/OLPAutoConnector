using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using static OLP.AutoConnector.Resources.SupportedFamilyNames;

namespace OLP.AutoConnector.Resources
{
    internal class SupportedFamilyVersions
    {
        internal static Dictionary<string, double> Railings = new()
        {
            {StairsRailing1_1, 7}, //1.1
            {StairsRailing1_2, 24}, //1.2
            {StairsRailing1_3, 6}, //1.5
            {StairsRailing2_1, 22}, //1.3
            {StairsRailing2_2, 4}, //1.4
            {StairsRailing2_3, 12}, //5.2
            {StairsRailing3, 16}, //п1.1
        };
    }
}
