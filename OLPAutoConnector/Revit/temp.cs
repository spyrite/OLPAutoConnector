using Autodesk.Revit.DB.Architecture;
using Autodesk.Revit.DB.Visual;
using OLP.AutoConnector.Resources;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace OLP.AutoConnector.Revit
{
    internal class temp
    {
        internal void CalculateHorizontalBalustersData()
        {
            /*double endPreAngle = HandrailAngle; //Угол поручня до концевика

            //Вычисление угла из плоскости
            double cZ = RailingsDistanceY / 2 * Tan(HorizontalBalustersConnectAngle); //Превышение стыка связей из плоскости (проекция Z)
            double cZD = cZ * Cos(endPreAngle); //Проекция превышения на плоскоть сечения связей
            double OPcor = Atan(cZD / (RailingsDistanceY / 2)); //Корректировка угла из плоскости 90 градусов
            HorizontalBalustersAngleOP = PI / 2 + OPcor * (Mirrored ? 1 : -1) - (RailingsAreCounter ? PI : 0);


            //Вычисление угла в плоскости
            double cZhr = cZ * Sin(endPreAngle); //Проекция превышения на ось связей
            double c2Y2 = (RailingsDistanceY / 2) / Cos(HorizontalBalustersConnectAngle); //Гипотенуза между превышением и половиной осевого расстояния между ограждениями
            double IPcor = Asin(cZhr / c2Y2); //Корректировка угла в плоскости 90 градусов
            HorizontalBalustersAngleIP = PI / 2 - IPcor * (Mirrored ? 1 : -1) * (RailingsAreCounter ? -1 : 1);

            //Вычисление удлинения cвязей
            double a2Axis = HorizontalBalustersAxisRadius * Tan(HorizontalBalustersAngleIP / 2);
            HorizontalBalustersAngleExtend = (RailingsDistanceY / 2) / Cos(HorizontalBalustersConnectAngle) - a2Axis;

            //Вычисление длины свеса горизонтальных связей
            HorizontalBalustersEndLength = HorizontalBalustersConnectXFromRefPlane
                - _railing.Symbol.LookupParameter(FamilyParameterNames.Railings[_railing.Symbol.FamilyName][25]).AsDouble() / 2
                - HorizontalBalustersDiameter / 2 * Sin(HandrailAngle)
                - a2Axis * Cos(HandrailAngle);*/
        }
    }
}
