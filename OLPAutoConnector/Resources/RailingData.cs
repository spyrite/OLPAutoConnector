using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Architecture;
using Autodesk.Revit.UI;
using OLP.AutoConnector.Customs;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Controls;
using static OLP.AutoConnector.Customs.XYZExtensions;
using static OLP.AutoConnector.Resources.SupportedFamilyNames;
using static System.Math;
using Frame = Autodesk.Revit.DB.Frame;

namespace OLP.AutoConnector.Resources
{
    public enum RailingPositionZ { Upper, Lower }

    public enum RailingSide { Left, Right }

    public enum RailingConnectionType
    {
        AngleAngle,
        HorizontAngle,
        AngleHorizont,
        HorizontHorizont
    }

    public enum RailingHandrailToConnect
    {
        Upper,
        Lower
    }

    public enum CalculateMode
    {
        ForHandrail,
        ForHorizontalBalusters
    }

    public class RailingData
    {
        //Статичные данные
        public static double MinRailingsDistanceY;
        public static double RailingsDistanceY;

        public static double HandrailConnectAngle;
        public static double HorizontalBalustersConnectAngle;

        public static XYZ HandrailConnectAxisDir;
        public static XYZ HorizontalBalustersConnectAxisDir;

        public static double HandrailConnectXFromEdgeSupport;
        public static double HorizontalBalustersConnectXFromEdgeSupport;

        public static Plane HandrailConnectionYOZPlane;
        public static Plane HorizontalBalustersConnectionYOZPlane;

        public static RailingConnectionType ConnectionType;
        public static RailingHandrailToConnect HandrailToConnect;

        private readonly Document _doc;
        private readonly FamilyInstance _railing;

        //Исходные данные
        public readonly string FamilyName;
        public readonly ElementId Id;
        public readonly ElementId HandrailEndTypeId;

        public readonly double HandrailEndAxisRadius;
        public readonly double HorizontalBalustersEndAxisRadius;

        public double HandrailDiameter;
        public double HorizontalBalustersDiameter;


        public double Angle;
        public readonly double StartEndRefDistance;
        public readonly double BottomTopRefDistance;

        
        public readonly bool SupportsLeft;
        public readonly bool SupportsRight;
        public readonly double HandrailLengthLeft;
        public readonly double HandrailLengthRight;
        public readonly double HorizontalBalustersLengthLeft;
        public readonly double HorizontalBalustersLengthRight;

        public readonly XYZ Origin;
        public readonly XYZ DirX;
        public readonly XYZ DirY;
        public readonly XYZ DirZ;
        public XYZ HandrailOrigin;
        public XYZ HandrailDirX;
        public XYZ HandrailDirY;
        public XYZ HandrailDirZ;
        public XYZ EdgeSupportOrigin;
        public XYZ HorizontalBalustersOrigin;

        public RailingPositionZ RailingPositionZ;

        public double HandrailConnectXFromRefPlane;
        public double HorizontalBalustersConnectXFromRefPlane;

        public double ConnectDZFromHandrailTop;
        public double ConnectDZFromHorizontalBalustersTop;
        public Plane HandrailConnectionXOYPlane;
        public Plane HorizontalBalustersConnectionXOYPlane;

        public double HandrailHeight { get; private set; }
        public double HorizontalBalustersHeight { get; private set; }

        public bool Mirrored { get; private set; }

        //Вычисляемые данные
        public bool FacingInside;
        public double EdgeSupportAlign;

        public double HandrailAngleExtend;
        public double HandrailHorizontExtend;
        public double HandrailAngleIP;
        public double HandrailAngleOP;
        public double HandrailEndAngleIP;
        public double HandrailEndAngleOP;
        public double HandrailEndLength;

        public double HorizontalBalustersAngleExtend;
        public double HorizontalBalustersHorizontExtend;
        public double HorizontalBalustersAngleIP;
        public double HorizontalBalustersAngleOP;
        public double HorizontalBalustersEndAngleIP;
        public double HorizontalBalustersEndAngleOP;
        public double HorizontalBalustersEndLength;

        //Редактируемые параметры
        public Parameter EdgeSupportAlignPar;

        public Parameter HandrailEndIsEnabledPar;
        public Parameter HandrailEndTypePar;
        public Parameter HandrailEndCapIsEnabledPar;
        public Parameter HandrailEndNotInRailingPar;

        public Parameter HandrailAngleExtendPar;
        public Parameter HandrailHorizontExtendPar;
        public Parameter HandrailAngleIPPar;
        public Parameter HandrailAngleOPPar;
        public Parameter HandrailEndAngleIPPar;
        public Parameter HandrailEndAngleOPPar;
        public Parameter HandrailEndLengthPar;
        public List<Parameter> HandrailEndOtherPars;

        public Parameter HorizontalBalustersEndIsEnabledPar;

        public Parameter HorizontalBalustersAngleExtendPar;
        public Parameter HorizontalBalustersHorizontExtendPar;
        public Parameter HorizontalBalustersAngleIPPar;
        public Parameter HorizontalBalustersAngleOPPar;
        public Parameter HorizontalBalustersEndAngleIPPar;
        public Parameter HorizontalBalustersEndAngleOPPar;
        public Parameter HorizontalBalustersEndLengthPar;
        public List<Parameter> HorizontalBalustersEndOtherPars;

        public RailingData(FamilyInstance railing)
        {
            _railing = railing;
            _doc = railing.Document;

            FamilyName = railing.Symbol.FamilyName;
            Id = railing.Id;
            HandrailEndTypeId = new FilteredElementCollector(_doc).OfClass(typeof(FamilySymbol)).Cast<FamilySymbol>()
                .FirstOrDefault(sym => sym.FamilyName == SubFamilyNames.Railings[FamilyName][2])?.Id ?? ElementId.InvalidElementId;

            HandrailEndAxisRadius = railing.Symbol.LookupParameter(FamilyParameterNames.Railings[railing.Symbol.FamilyName][16]).AsDouble();            

            HandrailLengthLeft = railing.GetParameterFromInstOrSym(FamilyParameterNames.Railings[FamilyName][5])?.AsDouble() ?? 0;
            HandrailLengthRight = railing.GetParameterFromInstOrSym(FamilyParameterNames.Railings[FamilyName][12])?.AsDouble() ?? 0;

            SupportsLeft = railing.GetParameterFromInstOrSym(FamilyParameterNames.Railings[FamilyName][26])?.AsInteger() == 1;
            SupportsRight = railing.GetParameterFromInstOrSym(FamilyParameterNames.Railings[FamilyName][28])?.AsInteger() == 1;

            Angle = _railing.Symbol.LookupParameter(FamilyParameterNames.Railings[FamilyName][18]).AsDouble();

            Origin = (railing.Location as LocationPoint).Point;
            DirX = railing.HandOrientation;
            DirY = railing.FacingOrientation;
            DirZ = XYZ.BasisZ;

            Mirrored = railing.Mirrored;

            UpdatePrimaryHandrailData(RailingHandrailToConnect.Upper);

            StartEndRefDistance = GetStartEndDistance();
            BottomTopRefDistance = StartEndRefDistance * Tan(railing.Symbol.LookupParameter(FamilyParameterNames.Railings[FamilyName][18]).AsDouble());

            HorizontalBalustersDiameter = railing.Symbol.LookupParameter(FamilyParameterNames.Railings[railing.Symbol.FamilyName][40])?.AsDouble() ?? 0;
            HorizontalBalustersEndAxisRadius = railing.Symbol.LookupParameter(FamilyParameterNames.Railings[railing.Symbol.FamilyName][41])?.AsDouble() ?? 0;

            HorizontalBalustersHeight = railing.Symbol.LookupParameter(FamilyParameterNames.Railings[railing.Symbol.FamilyName][62])?.AsDouble() ?? 0;
            if (HorizontalBalustersHeight > 0)
                HorizontalBalustersHeight -= 
                railing.Symbol.LookupParameter(FamilyParameterNames.Railings[railing.Symbol.FamilyName][25])?.AsDouble()/2 * Tan(Angle) ?? 0;



            HorizontalBalustersOrigin = GetHorizontalBalustersOrigin();

            HorizontalBalustersLengthLeft = railing.GetParameterFromInstOrSym(FamilyParameterNames.Railings[FamilyName][48])?.AsDouble() ?? 0;
            HorizontalBalustersLengthRight = railing.GetParameterFromInstOrSym(FamilyParameterNames.Railings[FamilyName][55])?.AsDouble() ?? 0;
        }

        public void UpdatePrimaryHandrailData(RailingHandrailToConnect handrailToConnect)
        {
            HandrailHeight = _railing.Symbol.LookupParameter(FamilyParameterNames.Railings[_railing.Symbol.FamilyName][30]).AsDouble();
            HandrailDiameter = _railing.Symbol.LookupParameter(FamilyParameterNames.Railings[_railing.Symbol.FamilyName][17]).AsDouble();

            FamilyInstance handrail = null;
            switch (handrailToConnect)
            {
                case RailingHandrailToConnect.Upper:
                    handrail = _railing.GetSubComponentIds().Select(id => _doc.GetElement(id) as FamilyInstance)
                    .OrderByDescending(h => (h.Location as LocationPoint).Point.Z)
                    .First(inst => inst.Symbol.FamilyName == SubFamilyNames.Railings[FamilyName][0]);
                    break;
                case RailingHandrailToConnect.Lower:
                    handrail = _railing.GetSubComponentIds().Select(id => _doc.GetElement(id) as FamilyInstance)
                    .OrderByDescending(h => (h.Location as LocationPoint).Point.Z)
                    .Last(inst => inst.Symbol.FamilyName == SubFamilyNames.Railings[FamilyName][0]);
                    break;
            }

            HandrailOrigin = (handrail.Location as LocationPoint).Point;
            HandrailDirX = handrail.HandOrientation;
            HandrailDirY = handrail.HandOrientation.CrossProduct(handrail.FacingOrientation);
            HandrailDirZ = handrail.FacingOrientation;
        }

        private XYZ GetHorizontalBalustersOrigin()
        {
            XYZ handrailOrigin = (_railing.GetSubComponentIds().Select(id => _doc.GetElement(id) as FamilyInstance)
                                    .First(inst => inst.Symbol.FamilyName == SubFamilyNames.Railings[FamilyName][0]).Location as LocationPoint).Point;
            Plane handrailPlane = Plane.CreateByNormalAndOrigin(DirY, handrailOrigin);
            XYZ horizontalBalustersOrigin = Origin.ProjectOnPlane(handrailPlane) + DirZ * (HorizontalBalustersHeight - HorizontalBalustersDiameter / Cos(Angle) / 2);
            return horizontalBalustersOrigin;
        }

        private double GetStartEndDistance()
        {
            return FamilyName switch
            {
                string when FamilyName == StairsRailing1_1
                || FamilyName == StairsRailing1_3
                => _railing.LookupParameter(FamilyParameterNames.Railings[_railing.Symbol.FamilyName][24]).AsDouble()
                                        - _railing.LookupParameter(FamilyParameterNames.Railings[_railing.Symbol.FamilyName][63]).AsDouble()
                                        - _railing.Symbol.LookupParameter(FamilyParameterNames.Railings[_railing.Symbol.FamilyName][25]).AsDouble() / 2,

                string when FamilyName == StairsRailing1_2
                => _railing.Symbol.LookupParameter(FamilyParameterNames.Railings[_railing.Symbol.FamilyName][24]).AsDouble()
                                        - _railing.Symbol.LookupParameter(FamilyParameterNames.Railings[_railing.Symbol.FamilyName][25]).AsDouble() / 2,

                string when FamilyName == StairsRailing2_1 || FamilyName == StairsRailing2_2 || FamilyName == StairsRailing2_3 
                => _railing.Symbol.LookupParameter(FamilyParameterNames.Railings[_railing.Symbol.FamilyName][19]).AsDouble(),

                string when FamilyName == StairsRailing3 
                => _railing.Symbol.LookupParameter(FamilyParameterNames.Railings[_railing.Symbol.FamilyName][19]).AsDouble(),

                _ => 0,
            };
        }

        internal void SetConnectionXOYPlane()
        {
            XYZ origin = Origin + (HandrailHeight + ConnectDZFromHandrailTop - HandrailDiameter / 2) * DirZ;
            XYZ dirX = (Mirrored ? -1 : 1) * DirX;

            switch (RailingPositionZ)
            {
                //Нижнее, тип 2, 3; Верхнее, тип 1
                case RailingPositionZ.Upper when FamilyName == StairsRailing1_1 || FamilyName == StairsRailing1_2 || FamilyName == StairsRailing1_3:
                case RailingPositionZ.Lower when FamilyName == StairsRailing2_1 || FamilyName == StairsRailing2_2 || FamilyName == StairsRailing2_3
                || FamilyName == StairsRailing3:
                    break;

                //Верхнее, тип 2, 3; Нижнее, тип 1
                case RailingPositionZ.Lower when FamilyName == StairsRailing1_1 || FamilyName == StairsRailing1_2 || FamilyName == StairsRailing1_3:
                    dirX = -dirX;
                    origin += BottomTopRefDistance * DirZ;
                    break;

                case RailingPositionZ.Upper when FamilyName == StairsRailing2_1 || FamilyName == StairsRailing2_2 || FamilyName == StairsRailing2_3
                || FamilyName == StairsRailing3:
                    dirX = -dirX;
                    origin -= BottomTopRefDistance * DirZ;
                    break;
            }

            XYZ dirY = dirX.CrossProduct(DirZ);

            HandrailConnectionXOYPlane = Plane.Create(new Frame(origin, dirX, dirY, DirZ));
        }

        internal void SetHorizontalBalustersConnectionXOYPlane()
        {
            XYZ origin = Origin + (HorizontalBalustersHeight + ConnectDZFromHorizontalBalustersTop - HorizontalBalustersDiameter / 2) * DirZ;
            XYZ dirX = (Mirrored ? -1 : 1) * DirX;
            switch (RailingPositionZ)
            {
                case RailingPositionZ.Upper: break;
                case RailingPositionZ.Lower:
                    dirX = -dirX;
                    origin += BottomTopRefDistance * DirZ;
                    break;
            }

            XYZ dirY = dirX.CrossProduct(DirZ);

            HorizontalBalustersConnectionXOYPlane = Plane.Create(new Frame(origin, dirX, dirY, DirZ));
        }

        internal XYZ GetEdgeRailingSupportOrigin(RailingSide side, bool includeLRSegments)
        {
            //Поиск всех стоек/кронштейнов
            List<FamilyInstance> supports = [.. _railing.GetSubComponentIds().Select(id => _doc.GetElement(id))
                .Cast<FamilyInstance>().Where(inst => 
                inst.Symbol.FamilyName == SubFamilyNames.Railings[FamilyName][1]
                ||
                (inst.GetTransform().BasisX.ABS().IsAlmostEqualTo(DirZ.ABS())
                & GetSupportsLengths()
                    .Contains(inst.get_Parameter(Guid.Parse(SupportedParameters.ADSK_Length))?.AsDouble() ?? 0))
                )];

            //Определение центральных точек
            List<XYZ> supportOrigins = [];
            switch (FamilyName)
            {
                case string when FamilyName == StairsRailing1_1 
                || FamilyName == StairsRailing1_2
                || FamilyName == StairsRailing1_3:
                case string when FamilyName == StairsRailing3:
                    supportOrigins = [.. supports.Select(inst => (inst.Location as LocationPoint).Point)];
                    break;
                case string when FamilyName == StairsRailing2_1 
                || FamilyName == StairsRailing2_2 
                || FamilyName == StairsRailing2_3:
                    foreach (FamilyInstance support in supports)
                    {
                        List<XYZ> origins = [.. support.GetSolids().Select(s => s.ComputeCentroid()).OrderBy(p => Multiply(p, DirX))];
                        XYZ originsDirX = (origins.Last() - origins.First()).Normalize();
                        if (originsDirX.IsAlmostEqualTo(DirX) & !includeLRSegments) continue;
                        supportOrigins.AddRange(origins);
                    }
                    break;
            }

            //Исключение стоек/кронштейнов на прямых участках ограждения
            /*if (!includeLRSegments)
            {
                if (SupportsLeft) supportOrigins = [.. supportOrigins.Where(p => Multiply(p, DirZ) != supportOrigins.Max(o => Multiply(o, DirZ)))];
                if (SupportsRight) supportOrigins = [.. supportOrigins.Where(p => Multiply(p, DirZ) != supportOrigins.Min(o => Multiply(o, DirZ)))];
            }*/

            return side switch
            {
                RailingSide.Left => supportOrigins.First(p => Multiply(p, DirX) == supportOrigins.Min(o => Multiply(o, DirX))),
                RailingSide.Right => supportOrigins.First(p => Multiply(p, DirX) == supportOrigins.Max(o => Multiply(o, DirX))),
                _ => null,
            };
        }

        //Определение (инициализация) заполняемых и обнуляемых параметров поручня
        //(Включая EdgeSupportAlignPar)
        internal void InitilizeHandrailParameters(RailingSide side)
        {
            switch (side)
            {
                case RailingSide.Left:
                    HandrailAngleExtendPar = _railing.LookupParameter(FamilyParameterNames.Railings[_railing.Symbol.FamilyName][0]);
                    HandrailHorizontExtendPar = _railing.LookupParameter(FamilyParameterNames.Railings[_railing.Symbol.FamilyName][5]);
                    HandrailAngleIPPar = _railing.LookupParameter(FamilyParameterNames.Railings[_railing.Symbol.FamilyName][3]);
                    HandrailAngleOPPar = _railing.LookupParameter(FamilyParameterNames.Railings[_railing.Symbol.FamilyName][4]);
                    HandrailEndIsEnabledPar = _railing.LookupParameter(FamilyParameterNames.Railings[_railing.Symbol.FamilyName][2]);
                    HandrailEndCapIsEnabledPar = _railing.LookupParameter(FamilyParameterNames.Railings[_railing.Symbol.FamilyName][20]);
                    HandrailEndTypePar = _railing.LookupParameter(FamilyParameterNames.Railings[_railing.Symbol.FamilyName][22]);
                    EdgeSupportAlignPar = _railing.LookupParameter(FamilyParameterNames.Railings[_railing.Symbol.FamilyName][35]);
                    break;
                case RailingSide.Right:
                    HandrailAngleExtendPar = _railing.LookupParameter(FamilyParameterNames.Railings[_railing.Symbol.FamilyName][1]);
                    HandrailHorizontExtendPar = _railing.LookupParameter(FamilyParameterNames.Railings[_railing.Symbol.FamilyName][12]);
                    HandrailAngleIPPar = _railing.LookupParameter(FamilyParameterNames.Railings[_railing.Symbol.FamilyName][10]);
                    HandrailAngleOPPar = _railing.LookupParameter(FamilyParameterNames.Railings[_railing.Symbol.FamilyName][11]);
                    HandrailEndIsEnabledPar = _railing.LookupParameter(FamilyParameterNames.Railings[_railing.Symbol.FamilyName][9]);
                    HandrailEndCapIsEnabledPar = _railing.LookupParameter(FamilyParameterNames.Railings[_railing.Symbol.FamilyName][21]);
                    HandrailEndTypePar = _railing.LookupParameter(FamilyParameterNames.Railings[_railing.Symbol.FamilyName][23]);
                    EdgeSupportAlignPar = _railing.LookupParameter(FamilyParameterNames.Railings[_railing.Symbol.FamilyName][36]);
                    break;
            }

            List<int> Ns = [];
            switch (ConnectionType, RailingPositionZ, side)
            {
                case (RailingConnectionType.HorizontAngle, RailingPositionZ.Upper, RailingSide.Left)
                or (RailingConnectionType.AngleHorizont, RailingPositionZ.Lower, RailingSide.Left)
                or (RailingConnectionType.HorizontHorizont, _, RailingSide.Left):
                    Ns = [6, 7, 8, 3, 4, 5];
                    break;

                case (RailingConnectionType.HorizontAngle, RailingPositionZ.Upper, RailingSide.Right)
                or (RailingConnectionType.AngleHorizont, RailingPositionZ.Lower, RailingSide.Right)
                or (RailingConnectionType.HorizontHorizont, _, RailingSide.Right):
                    Ns = [13, 14, 15, 10, 11, 12];
                    break;

                case (_, _, RailingSide.Left):
                    Ns = [3, 4, 5, 6, 7, 8];
                    break;

                case (_, _, RailingSide.Right):
                    Ns = [10, 11, 12, 13, 14, 15];
                    break;
            }

            HandrailEndAngleIPPar = _railing.LookupParameter(FamilyParameterNames.Railings[_railing.Symbol.FamilyName][Ns[0]]);
            HandrailEndAngleOPPar = _railing.LookupParameter(FamilyParameterNames.Railings[_railing.Symbol.FamilyName][Ns[1]]);
            HandrailEndLengthPar = _railing.LookupParameter(FamilyParameterNames.Railings[_railing.Symbol.FamilyName][Ns[2]]);
            HandrailEndOtherPars = [.. new List<int> { Ns[3], Ns[4], Ns[5] }
                    .Select(i => _railing.LookupParameter(FamilyParameterNames.Railings[_railing.Symbol.FamilyName][i]))];

            switch (side)
            {
                case RailingSide.Left when FamilyName == StairsRailing1_1 
                || FamilyName == StairsRailing1_2
                || FamilyName == StairsRailing1_3:
                    HandrailEndOtherPars.Add(_railing.LookupParameter(FamilyParameterNames.Railings[_railing.Symbol.FamilyName][31]));
                    break;
                case RailingSide.Left when FamilyName == StairsRailing2_1 
                || FamilyName == StairsRailing2_2 
                || FamilyName == StairsRailing2_3
                || FamilyName == StairsRailing3:
                    HandrailEndNotInRailingPar = _railing.LookupParameter(FamilyParameterNames.Railings[_railing.Symbol.FamilyName][33]);
                    HandrailEndOtherPars.Add(_railing.LookupParameter(FamilyParameterNames.Railings[_railing.Symbol.FamilyName][31]));
                    break;
                case RailingSide.Right when FamilyName == StairsRailing1_1 
                || FamilyName == StairsRailing1_2
                || FamilyName == StairsRailing1_3:
                    HandrailEndOtherPars.Add(_railing.LookupParameter(FamilyParameterNames.Railings[_railing.Symbol.FamilyName][32]));
                    break;
                case RailingSide.Right when FamilyName == StairsRailing2_1 
                || FamilyName == StairsRailing2_2 
                || FamilyName == StairsRailing2_3
                || FamilyName == StairsRailing3:
                    HandrailEndNotInRailingPar = _railing.LookupParameter(FamilyParameterNames.Railings[_railing.Symbol.FamilyName][34]);
                    HandrailEndOtherPars.Add(_railing.LookupParameter(FamilyParameterNames.Railings[_railing.Symbol.FamilyName][32]));
                    break;
            }
        }

        //Определение (инициализация) заполняемых и обнуляемых параметров горизонтальных связей
        internal void InitilizeHorizontalBalustersParameters(RailingSide side)
        {
            /*List<int> Ns = [];
            switch (side)
            {
                case RailingSide.Left:
                    HorizontalBalustersEndIsEnabledPar = _railing.LookupParameter(FamilyParameterNames.Railings[_railing.Symbol.FamilyName][42]);
                    HorizontalBalustersLengthPar = _railing.LookupParameter(FamilyParameterNames.Railings[_railing.Symbol.FamilyName][43]);
                    HorizontalBalustersAngleIPPar = _railing.LookupParameter(FamilyParameterNames.Railings[_railing.Symbol.FamilyName][46]);
                    HorizontalBalustersAngleOPPar = _railing.LookupParameter(FamilyParameterNames.Railings[_railing.Symbol.FamilyName][47]);
                    HorizontalBalustersAngleExtendPar = _railing.LookupParameter(FamilyParameterNames.Railings[_railing.Symbol.FamilyName][48]);
                    HorizontalBalustersEndOtherPars = [.. new List<int> { 44, 45 }
                                                    .Select(i => _railing.LookupParameter(FamilyParameterNames.Railings[_railing.Symbol.FamilyName][i]))];
                    break;
                case RailingSide.Right:
                    HorizontalBalustersEndIsEnabledPar = _railing.LookupParameter(FamilyParameterNames.Railings[_railing.Symbol.FamilyName][49]);
                    HorizontalBalustersLengthPar = _railing.LookupParameter(FamilyParameterNames.Railings[_railing.Symbol.FamilyName][50]);
                    HorizontalBalustersAngleIPPar = _railing.LookupParameter(FamilyParameterNames.Railings[_railing.Symbol.FamilyName][53]);
                    HorizontalBalustersAngleOPPar = _railing.LookupParameter(FamilyParameterNames.Railings[_railing.Symbol.FamilyName][54]);
                    HorizontalBalustersAngleExtendPar = _railing.LookupParameter(FamilyParameterNames.Railings[_railing.Symbol.FamilyName][55]);
                    HorizontalBalustersEndOtherPars = [.. new List<int> { 51, 52 }
                                                    .Select(i => _railing.LookupParameter(FamilyParameterNames.Railings[_railing.Symbol.FamilyName][i]))];
                    break;
            }*/

            switch (side)
            {
                case RailingSide.Left:
                    HorizontalBalustersAngleExtendPar = _railing.LookupParameter(FamilyParameterNames.Railings[_railing.Symbol.FamilyName][43]);
                    HorizontalBalustersHorizontExtendPar = _railing.LookupParameter(FamilyParameterNames.Railings[_railing.Symbol.FamilyName][48]);
                    HorizontalBalustersAngleIPPar = _railing.LookupParameter(FamilyParameterNames.Railings[_railing.Symbol.FamilyName][46]);
                    HorizontalBalustersAngleOPPar = _railing.LookupParameter(FamilyParameterNames.Railings[_railing.Symbol.FamilyName][47]);
                    HorizontalBalustersEndIsEnabledPar = _railing.LookupParameter(FamilyParameterNames.Railings[_railing.Symbol.FamilyName][42]);
                    
                    break;
                case RailingSide.Right:
                    HorizontalBalustersAngleExtendPar = _railing.LookupParameter(FamilyParameterNames.Railings[_railing.Symbol.FamilyName][50]);
                    HorizontalBalustersHorizontExtendPar = _railing.LookupParameter(FamilyParameterNames.Railings[_railing.Symbol.FamilyName][55]);
                    HorizontalBalustersAngleIPPar = _railing.LookupParameter(FamilyParameterNames.Railings[_railing.Symbol.FamilyName][53]);
                    HorizontalBalustersAngleOPPar = _railing.LookupParameter(FamilyParameterNames.Railings[_railing.Symbol.FamilyName][54]);
                    HorizontalBalustersEndIsEnabledPar = _railing.LookupParameter(FamilyParameterNames.Railings[_railing.Symbol.FamilyName][49]);
                    
                    break;
            }

            List<int> Ns = [];
            switch (ConnectionType, RailingPositionZ, side)
            {
                case (RailingConnectionType.HorizontAngle, RailingPositionZ.Upper, RailingSide.Left)
                or (RailingConnectionType.AngleHorizont, RailingPositionZ.Lower, RailingSide.Left)
                or (RailingConnectionType.HorizontHorizont, _, RailingSide.Left):
                    Ns = [56, 57, 58, 46, 47, 48];
                    break;

                case (RailingConnectionType.HorizontAngle, RailingPositionZ.Upper, RailingSide.Right)
                or (RailingConnectionType.AngleHorizont, RailingPositionZ.Lower, RailingSide.Right)
                or (RailingConnectionType.HorizontHorizont, _, RailingSide.Right):
                    Ns = [59, 60, 61, 53, 54, 55];
                    break;

                case (_, _, RailingSide.Left):
                    Ns = [46, 47, 48, 56, 57, 58];
                    break;

                case (_, _, RailingSide.Right):
                    Ns = [53, 54, 55, 59, 60, 61];
                    break;
            }

            HorizontalBalustersEndAngleIPPar = _railing.LookupParameter(FamilyParameterNames.Railings[_railing.Symbol.FamilyName][Ns[0]]);
            HorizontalBalustersEndAngleOPPar = _railing.LookupParameter(FamilyParameterNames.Railings[_railing.Symbol.FamilyName][Ns[1]]);
            HorizontalBalustersEndLengthPar = _railing.LookupParameter(FamilyParameterNames.Railings[_railing.Symbol.FamilyName][Ns[2]]);
            HorizontalBalustersEndOtherPars = [.. new List<int> { Ns[3], Ns[4], Ns[5] }
                    .Select(i => _railing.LookupParameter(FamilyParameterNames.Railings[_railing.Symbol.FamilyName][i]))];

            switch (side)
            {
                case RailingSide.Left:
                    HorizontalBalustersEndOtherPars.Add(_railing.LookupParameter(FamilyParameterNames.Railings[_railing.Symbol.FamilyName][44]));
                    HorizontalBalustersEndOtherPars.Add(_railing.LookupParameter(FamilyParameterNames.Railings[_railing.Symbol.FamilyName][45]));
                    break;

                case RailingSide.Right:
                    HorizontalBalustersEndOtherPars.Add(_railing.LookupParameter(FamilyParameterNames.Railings[_railing.Symbol.FamilyName][51]));
                    HorizontalBalustersEndOtherPars.Add(_railing.LookupParameter(FamilyParameterNames.Railings[_railing.Symbol.FamilyName][52]));
                    break;
            }

            /*switch (side)
            {
                case RailingSide.Left when FamilyName == StairsRailing1_1
                || FamilyName == StairsRailing1_2
                || FamilyName == StairsRailing1_3:
                    HorizontalBalustersEndOtherPars.Add(_railing.LookupParameter(FamilyParameterNames.Railings[_railing.Symbol.FamilyName][31]));
                    break;

                case RailingSide.Right when FamilyName == StairsRailing1_1
                || FamilyName == StairsRailing1_2
                || FamilyName == StairsRailing1_3:
                    HorizontalBalustersEndOtherPars.Add(_railing.LookupParameter(FamilyParameterNames.Railings[_railing.Symbol.FamilyName][32]));
                    break;
            }*/
        }

        //Вычисления параметров концевиков и удлинения поручней
        internal bool CalculateData(CalculateMode mode, out List<int> failureKeys)
        {
            failureKeys = [];

            
            double endPreAngle = 0; //Угол поручня до концевика

            switch (RailingPositionZ, ConnectionType)
            {
                case (RailingPositionZ.Upper, RailingConnectionType.AngleHorizont):
                case (RailingPositionZ.Lower, RailingConnectionType.HorizontAngle):
                case (_, RailingConnectionType.AngleAngle):
                    endPreAngle = Angle;
                    break;
            }

            
            //Вычисление угла из плоскости
            double cZ = RailingsDistanceY / 2 * Tan(mode == CalculateMode.ForHorizontalBalusters ? HorizontalBalustersConnectAngle : HandrailConnectAngle); //Превышение стыка поручня из плоскости (проекция Z)
            double cZD = cZ * Cos(endPreAngle); //Проекция превышения на плоскоть сечения поручня
            double OPcor = Atan(cZD / (RailingsDistanceY / 2)); //Корректировка угла из плоскости 90 градусов
            double angleOP = 0;


            

            
            switch (RailingPositionZ, ConnectionType)
            {
                //Семейство ограждения лестницы 1.1, 1.2, 1.5
                case (RailingPositionZ.Upper, RailingConnectionType.AngleHorizont) when FamilyName == StairsRailing1_1 
                || FamilyName == StairsRailing1_2
                || FamilyName == StairsRailing1_3:
                case (RailingPositionZ.Upper, RailingConnectionType.AngleAngle) when FamilyName == StairsRailing1_1 
                || FamilyName == StairsRailing1_2
                || FamilyName == StairsRailing1_3:
                    angleOP = PI / 2 + OPcor * (mode == CalculateMode.ForHorizontalBalusters ? 1 : -1) * (Mirrored ? 1 : -1) - (FacingInside ? 0 : PI);
                    break;

                case (RailingPositionZ.Lower, RailingConnectionType.AngleHorizont) when FamilyName == StairsRailing1_1
                || FamilyName == StairsRailing1_2
                || FamilyName == StairsRailing1_3:
                case (RailingPositionZ.Lower, RailingConnectionType.HorizontHorizont) when FamilyName == StairsRailing1_1
                || FamilyName == StairsRailing1_2
                || FamilyName == StairsRailing1_3:
                    angleOP = PI / 2 - OPcor * (Mirrored ? 1 : -1) - (FacingInside ? 0 : PI);
                    break;

                case (RailingPositionZ.Upper, RailingConnectionType.HorizontAngle) when FamilyName == StairsRailing1_1 
                || FamilyName == StairsRailing1_2
                || FamilyName == StairsRailing1_3:
                case (RailingPositionZ.Upper, RailingConnectionType.HorizontHorizont) when FamilyName == StairsRailing1_1 
                || FamilyName == StairsRailing1_2
                || FamilyName == StairsRailing1_3:

                    switch (mode)
                    {
                        case CalculateMode.ForHandrail:
                            angleOP = -PI / 2 + OPcor * (Mirrored ? 1 : -1) + (FacingInside ? 0 : PI);
                            break;
                        case CalculateMode.ForHorizontalBalusters:
                            angleOP = PI / 2 - OPcor * (Mirrored ? 1 : -1) + (FacingInside ? 0 : PI);
                            break;
                    }
                    
                    break;

                case (RailingPositionZ.Lower, RailingConnectionType.HorizontAngle) when FamilyName == StairsRailing1_1 
                || FamilyName == StairsRailing1_2
                || FamilyName == StairsRailing1_3:
                case (RailingPositionZ.Lower, RailingConnectionType.AngleAngle) when FamilyName == StairsRailing1_1 
                || FamilyName == StairsRailing1_2
                || FamilyName == StairsRailing1_3:
                    angleOP = PI / 2 + OPcor //* (mode == CalculateMode.ForHorizontalBalusters ? -1 : 1)
                        * (Mirrored ? 1 : -1) - (FacingInside ? 0 : PI);
                    break;

                //Семейство ограждения лестницы 1.3, 1.4, 5.2 (верхний поручень)
                case (RailingPositionZ.Upper, RailingConnectionType.AngleHorizont) when FamilyName == StairsRailing2_1 
                || FamilyName == StairsRailing2_2 
                || (FamilyName == StairsRailing2_3 & HandrailToConnect == RailingHandrailToConnect.Upper):
                case (RailingPositionZ.Lower, RailingConnectionType.HorizontAngle) when FamilyName == StairsRailing2_1 
                || FamilyName == StairsRailing2_2 
                || (FamilyName == StairsRailing2_3 & HandrailToConnect == RailingHandrailToConnect.Upper):
                    angleOP = PI / 2 + OPcor * (Mirrored ? -1 : 1) - (FacingInside ? 0 : PI);
                    break;

                case (RailingPositionZ.Upper, RailingConnectionType.AngleAngle) when FamilyName == StairsRailing2_1 
                || FamilyName == StairsRailing2_2 
                || (FamilyName == StairsRailing2_3 & HandrailToConnect == RailingHandrailToConnect.Upper):
                    angleOP = PI / 2 + OPcor * (Mirrored ? -1 : 1) - (FacingInside ? 0 : PI);
                    break;

                case (RailingPositionZ.Upper, RailingConnectionType.HorizontAngle) when FamilyName == StairsRailing2_1 
                || FamilyName == StairsRailing2_2 
                || (FamilyName == StairsRailing2_3 & HandrailToConnect == RailingHandrailToConnect.Upper):
                case (RailingPositionZ.Lower, RailingConnectionType.AngleHorizont) when FamilyName == StairsRailing2_1 
                || FamilyName == StairsRailing2_2 
                || (FamilyName == StairsRailing2_3 & HandrailToConnect == RailingHandrailToConnect.Upper):
                case (_, RailingConnectionType.HorizontHorizont) when FamilyName == StairsRailing2_1 
                || FamilyName == StairsRailing2_2 
                || (FamilyName == StairsRailing2_3 & HandrailToConnect == RailingHandrailToConnect.Upper):
                    angleOP = PI / 2 + OPcor * (Mirrored ? 1 : -1) - (FacingInside ? 0 : PI);
                    break;

                case (RailingPositionZ.Lower, RailingConnectionType.AngleAngle) when FamilyName == StairsRailing2_1 
                || FamilyName == StairsRailing2_2
                || (FamilyName == StairsRailing2_3 & HandrailToConnect == RailingHandrailToConnect.Upper):
                    angleOP = PI / 2 - OPcor * (Mirrored ? 1 : -1) - (FacingInside ? 0 : PI);
                    break;


                //Семейство поручня 1.1
                case (RailingPositionZ.Upper, RailingConnectionType.AngleHorizont) when FamilyName == StairsRailing3:
                case (RailingPositionZ.Lower, RailingConnectionType.HorizontAngle) when FamilyName == StairsRailing3:
                case (_, RailingConnectionType.AngleAngle) when FamilyName == StairsRailing3:
                    angleOP = -PI / 2 - OPcor * (Mirrored ? 1 : -1) + (FacingInside ? PI : 0);
                    break;

                case (RailingPositionZ.Upper, RailingConnectionType.HorizontAngle) when FamilyName == StairsRailing3:
                case (RailingPositionZ.Upper, RailingConnectionType.HorizontHorizont) when FamilyName == StairsRailing3:
                    angleOP = -PI / 2 - OPcor * (HandrailEndNotInRailingPar?.AsInteger() == 1 & SupportsRight == true ? 1 : -1) * (Mirrored ? 1 : -1) + (FacingInside ? PI : 0);
                    break;

                case (RailingPositionZ.Lower, RailingConnectionType.AngleHorizont) when FamilyName == StairsRailing3:
                case (RailingPositionZ.Lower, RailingConnectionType.HorizontHorizont) when FamilyName == StairsRailing3:
                    angleOP = -PI / 2 - OPcor * (HandrailEndNotInRailingPar?.AsInteger() == 1 & SupportsLeft == true ? 1 : -1) * (Mirrored ? 1 : -1) + (FacingInside ? PI : 0);
                    break;

                //Ограждение 5.2(нижний поручень)
                case (RailingPositionZ.Upper, RailingConnectionType.AngleHorizont) when FamilyName == StairsRailing2_3 & HandrailToConnect == RailingHandrailToConnect.Lower:
                case (RailingPositionZ.Lower, RailingConnectionType.HorizontAngle) when FamilyName == StairsRailing2_3 & HandrailToConnect == RailingHandrailToConnect.Lower:
                case (_, RailingConnectionType.AngleAngle) when FamilyName == StairsRailing2_3 & HandrailToConnect == RailingHandrailToConnect.Lower:
                    angleOP = -(-PI / 2 + OPcor + (FacingInside ? 0 : PI));
                    break;

                case (RailingPositionZ.Upper, RailingConnectionType.HorizontAngle) when (FamilyName == StairsRailing2_3 & HandrailToConnect == RailingHandrailToConnect.Lower):
                case (RailingPositionZ.Upper, RailingConnectionType.HorizontHorizont) when (FamilyName == StairsRailing2_3 & HandrailToConnect == RailingHandrailToConnect.Lower):
                    angleOP = -(-PI / 2 + OPcor * (HandrailEndNotInRailingPar?.AsInteger() == 1 & SupportsRight == true ? 1 : -1) + (FacingInside ? 0 : PI));
                    break;

                case (RailingPositionZ.Lower, RailingConnectionType.AngleHorizont) when (FamilyName == StairsRailing2_3 & HandrailToConnect == RailingHandrailToConnect.Lower):
                case (RailingPositionZ.Lower, RailingConnectionType.HorizontHorizont) when (FamilyName == StairsRailing2_3 & HandrailToConnect == RailingHandrailToConnect.Lower):
                    angleOP = -(-PI / 2 + OPcor * (HandrailEndNotInRailingPar?.AsInteger() == 1 & SupportsLeft == true ? 1 : -1) + (FacingInside ? 0 : PI));
                    break;
            }
            

            switch (mode)
            {
                case CalculateMode.ForHandrail: HandrailEndAngleOP = angleOP; break;
                case CalculateMode.ForHorizontalBalusters: HorizontalBalustersEndAngleOP = angleOP; break;
            }


            //Вычисление угла в плоскости
            double cZhr = cZ * Sin(endPreAngle); //Проекция превышения на ось поручня
            double c2Y2 = (RailingsDistanceY / 2) / Cos(mode == CalculateMode.ForHorizontalBalusters 
                ? HorizontalBalustersConnectAngle 
                : HandrailConnectAngle); //Гипотенуза между превышением и половиной осевого расстояния между ограждениями
            double IPcor = Asin(cZhr / c2Y2); //Корректировка угла в плоскости 90 градусов
            double angleIP = 0;
            switch (FamilyName)
            {
                case string when FamilyName == StairsRailing1_1 
                || FamilyName == StairsRailing1_2
                || FamilyName == StairsRailing1_3:
                    angleIP = PI / 2 - IPcor * (Mirrored ? 1 : -1) * (FacingInside ? 1 : -1);
                    break;
                case string when FamilyName == StairsRailing2_1 
                || FamilyName == StairsRailing2_2
                || (FamilyName == StairsRailing2_3 & HandrailToConnect == RailingHandrailToConnect.Upper):
                    angleIP = PI / 2 - IPcor * (Mirrored ? -1 : 1) * (FacingInside ? 1 : -1);
                    break;
                case string when FamilyName == StairsRailing3
                || (FamilyName == StairsRailing2_3 & HandrailToConnect == RailingHandrailToConnect.Lower):
                    angleIP = PI / 2 - IPcor * (Mirrored ? -1 : 1) * (FacingInside ? 1 : -1);
                    break;
            }

            switch (mode)
            {
                case CalculateMode.ForHandrail: HandrailEndAngleIP = angleIP; break;
                case CalculateMode.ForHorizontalBalusters: HorizontalBalustersEndAngleIP = angleIP; break;
            }


            //Вычисление удлинения поручня
            double a2Axis = (mode == CalculateMode.ForHorizontalBalusters ? HorizontalBalustersEndAxisRadius : HandrailEndAxisRadius) 
                * Tan(angleIP / 2);

            switch (RailingPositionZ, ConnectionType)
            {
                case (RailingPositionZ.Upper, RailingConnectionType.HorizontAngle)
                or (RailingPositionZ.Lower, RailingConnectionType.AngleHorizont)
                or (_, RailingConnectionType.HorizontHorizont):
                    CalculateAngles(mode);
                    int failureKey = CalculateHorizontExtend(mode, a2Axis);
                    if (failureKey > -1)
                    {
                        failureKeys.Add(failureKey);
                        return false;
                    }
                    break;

                default:
                    if (CalculateAngleExtend(mode, a2Axis, angleIP) == false)
                    {
                        failureKeys.Add(mode == CalculateMode.ForHorizontalBalusters? 10 : 7);
                        return false;
                    }
                    break;
            }

            //Вычисление удлинения концевика
            switch (mode)
            {
                case CalculateMode.ForHandrail:
                    HandrailEndLength = (RailingsDistanceY / 2) / Cos(HandrailConnectAngle) - a2Axis;
                    break;
                case CalculateMode.ForHorizontalBalusters:
                    HorizontalBalustersEndLength = (RailingsDistanceY / 2) / Cos(HorizontalBalustersConnectAngle) - a2Axis;
                    break;
            }
            
            return true;
        }

        //Вычисление удлинения поручня в горизонтальном положении
        private int CalculateHorizontExtend(CalculateMode mode, double a2Axis)
        {
            double angleExtend = 0;
            switch (RailingPositionZ)
            {
                case RailingPositionZ.Upper when FamilyName == StairsRailing1_1 
                || FamilyName == StairsRailing1_2
                || FamilyName == StairsRailing1_3:
                    switch (mode)
                    {
                        case CalculateMode.ForHandrail:
                            angleExtend = -ConnectDZFromHandrailTop / Tan(Angle) 
                                - ((2 * (HandrailEndAxisRadius - HandrailDiameter / 2) * Sin(Angle / 2) * Sin(Angle / 2)
                                + HandrailDiameter / 2 * Sin(Angle) * Tan(Angle)) / Tan(Angle));
                            break;
                        case CalculateMode.ForHorizontalBalusters:
                            angleExtend = (-ConnectDZFromHorizontalBalustersTop
                                - (HorizontalBalustersEndAxisRadius - HorizontalBalustersDiameter / 2) * (1 - Cos(Angle))
                                - _railing.Symbol.LookupParameter(FamilyParameterNames.Railings[_railing.Symbol.FamilyName][25]).AsDouble() / 2 * Tan(Angle))
                                / Sin(Angle);
                            break;
                    }
                    break;

                case RailingPositionZ.Lower when FamilyName == StairsRailing1_1 
                || FamilyName == StairsRailing1_2
                || FamilyName == StairsRailing1_3:
                    switch (mode)
                    {
                        case CalculateMode.ForHandrail:
                            angleExtend = ConnectDZFromHandrailTop / Tan(Angle) - ((2 * (HandrailEndAxisRadius
                                + HandrailDiameter / 2) * Sin(Angle / 2) * Sin(Angle / 2)
                                - HandrailDiameter / 2 * Sin(Angle) * Tan(Angle)) / Tan(Angle));
                            break;
                        case CalculateMode.ForHorizontalBalusters:
                            angleExtend = (ConnectDZFromHorizontalBalustersTop
                                - (HorizontalBalustersEndAxisRadius + HorizontalBalustersDiameter / 2) * (1 - Cos(Angle))
                                - _railing.Symbol.LookupParameter(FamilyParameterNames.Railings[_railing.Symbol.FamilyName][25]).AsDouble() / 2 * Tan(Angle))
                                / Sin(Angle)
                                + HorizontalBalustersDiameter * Tan(Angle);
                            break;
                    }

                    break;


                case RailingPositionZ.Upper when mode == CalculateMode.ForHandrail & (FamilyName == StairsRailing2_1
                || FamilyName == StairsRailing2_2 
                || FamilyName == StairsRailing2_3
                || FamilyName == StairsRailing3):
                    angleExtend = - ConnectDZFromHandrailTop / Sin(Angle);
                    break;
                case RailingPositionZ.Lower when mode == CalculateMode.ForHandrail & (FamilyName == StairsRailing2_1
                || FamilyName == StairsRailing2_2 
                || FamilyName == StairsRailing2_3
                || FamilyName == StairsRailing3):
                    angleExtend = ConnectDZFromHandrailTop / Sin(Angle);
                    break;
            }


            if (mode == CalculateMode.ForHorizontalBalusters & angleExtend < 0) return 10;
            


            

            switch (mode)
            {
                case CalculateMode.ForHandrail:

                    if (angleExtend * Cos(Angle) > HandrailConnectXFromRefPlane
                        - _railing.Symbol.LookupParameter(FamilyParameterNames.Railings[_railing.Symbol.FamilyName][25]).AsDouble() / 2)
                            return 11;

                    HandrailAngleExtend = angleExtend;
                    XYZ p0 = HandrailOrigin;
                    XYZ p1 = HandrailOrigin.ProjectOnPlane(HandrailConnectionXOYPlane, (PI / 2 - Angle) 
                        * (Mirrored ? 1 : -1), HandrailConnectionXOYPlane.XVec);

                    //ТЕСТ
                    /*Plane railingPlane = Plane.Create(new Frame(HandrailOrigin, DirX, DirZ, DirY));
                    using (Transaction tx = new(_doc, "OLP test")) { tx.Start(); _doc.Create.NewModelCurve(Line.CreateBound(p0, p1), SketchPlane.Create(_doc, railingPlane)); tx.Commit(); }*/

                    HandrailConnectionYOZPlane.Project(p1, out _, out HandrailHorizontExtend);
                    HandrailHorizontExtend -= a2Axis + HandrailEndAxisRadius * Tan(Angle / 2);
                    break;

                case CalculateMode.ForHorizontalBalusters:

                    if (angleExtend * Cos(Angle) > HorizontalBalustersConnectXFromRefPlane
                        - _railing.Symbol.LookupParameter(FamilyParameterNames.Railings[_railing.Symbol.FamilyName][25]).AsDouble() / 2) 
                            return 12;

                    HorizontalBalustersAngleExtend = angleExtend;
                    p0 = HorizontalBalustersOrigin;
                    p1 = HorizontalBalustersOrigin.ProjectOnPlane(HorizontalBalustersConnectionXOYPlane, (PI / 2 - Angle) 
                        * (Mirrored ? 1 : -1), HorizontalBalustersConnectionXOYPlane.XVec);

                    //ТЕСТ
                    /*Plane railingPlane2 = Plane.Create(new Frame(HorizontalBalustersOrigin, DirX, DirZ, DirY));
                    using (Transaction tx = new(_doc, "OLP test")) { tx.Start(); _doc.Create.NewModelCurve(Line.CreateBound(p0, p1), SketchPlane.Create(_doc, railingPlane2)); tx.Commit(); }*/

                    HorizontalBalustersConnectionYOZPlane.Project(p1, out _, out HorizontalBalustersHorizontExtend);
                    HorizontalBalustersHorizontExtend -= a2Axis + HorizontalBalustersEndAxisRadius * Tan(Angle / 2);
                    break;

            }


            if (HandrailHorizontExtend < 0) return mode == CalculateMode.ForHorizontalBalusters ? 10 : 7;


            if (mode == CalculateMode.ForHandrail & EdgeSupportOrigin != null)
            {
                HandrailConnectionYOZPlane.ProjectWithToken(EdgeSupportOrigin, out EdgeSupportAlign);
                EdgeSupportAlign = /*(Mirrored ? -1 : 1) **/ EdgeSupportAlign - HandrailEndAxisRadius;
                if (EdgeSupportAlign < 0) return 5;
            }

            return -1;
        }

        //Вычисление удлинения поручня в положении под углом
        private bool CalculateAngleExtend(CalculateMode mode, double a2Axis, double angleIP)
        {
            double a2Top = (HandrailEndAxisRadius - HandrailDiameter / 2)  * Tan(angleIP / 2);
            double angleExtend = 0;
            switch (FamilyName)
            {
                case string when FamilyName == StairsRailing1_1 
                || FamilyName == StairsRailing1_2
                || FamilyName == StairsRailing1_3:
                    angleExtend = mode == CalculateMode.ForHorizontalBalusters
                        ? (HorizontalBalustersConnectXFromRefPlane
                            - _railing.Symbol.LookupParameter(FamilyParameterNames.Railings[_railing.Symbol.FamilyName][25]).AsDouble() / 2) / Cos(Angle)
                            + HorizontalBalustersDiameter / 2 * Tan(Angle) - a2Axis

                        : HandrailConnectXFromRefPlane - a2Axis * Cos(Angle);
                    if (mode == CalculateMode.ForHorizontalBalusters & angleExtend < 0) return false;
                    break;

                case string when mode == CalculateMode.ForHandrail & (FamilyName == StairsRailing2_1 
                || FamilyName == StairsRailing2_2 
                || FamilyName == StairsRailing2_3):
                    switch (RailingPositionZ)
                    {
                        case RailingPositionZ.Upper:
                            angleExtend = HandrailConnectXFromRefPlane / Cos(Angle) /** (Mirrored ? -1 : 1)*/ - (a2Axis - a2Top - HandrailDiameter / 2 * Tan(Angle));
                            break;
                        case RailingPositionZ.Lower:
                            angleExtend = HandrailConnectXFromRefPlane / Cos(Angle) /** (Mirrored ? -1 : 1)*/ + (a2Axis - a2Top - HandrailDiameter / 2 * Tan(Angle));
                            break;
                    }
                    //if (angleExtend < 0) return false;
                    break;

                case string when mode == CalculateMode.ForHandrail & FamilyName == StairsRailing3:
                    switch (RailingPositionZ)
                    {
                        case RailingPositionZ.Upper:
                            angleExtend = HandrailConnectXFromRefPlane / Cos(Angle) /** (Mirrored ? -1 : 1)*/ - (a2Axis - a2Top - HandrailDiameter / 2 * Tan(Angle));
                            break;
                        case RailingPositionZ.Lower:
                            angleExtend = HandrailConnectXFromRefPlane / Cos(Angle) /** (Mirrored ? -1 : 1)*/ + (a2Axis - a2Top - HandrailDiameter / 2 * Tan(Angle));
                            break;
                    }
                    if (angleExtend < 0) return false;
                    break;
            }

            switch (mode)
            {
                case CalculateMode.ForHandrail: HandrailAngleExtend = angleExtend; break;
                case CalculateMode.ForHorizontalBalusters: HorizontalBalustersAngleExtend = angleExtend; break;
            }

            return true;
        }

        //Вычисление углов загиба поручня
        private void CalculateAngles(CalculateMode mode)
        {
            double angleIP = Angle;
            double angleOP = 0;
            switch (FamilyName)
            {
                case string when FamilyName == StairsRailing1_1 
                || FamilyName == StairsRailing1_2
                || FamilyName == StairsRailing1_3:
                    switch (RailingPositionZ, mode)
                    {
                        case (RailingPositionZ.Upper, CalculateMode.ForHandrail):
                            angleOP = PI;
                            break;
                        case (_, CalculateMode.ForHorizontalBalusters):
                        case (RailingPositionZ.Lower, CalculateMode.ForHandrail):
                            angleOP = 0;
                            break;
                    }
                    break;

                case string when FamilyName == StairsRailing2_1 
                || FamilyName == StairsRailing2_2 
                || FamilyName == StairsRailing2_3:
                case string when FamilyName == StairsRailing3:
                    angleOP = 0;
                    break;
            }

            switch (mode)
            {
                case CalculateMode.ForHandrail: 
                    HandrailAngleIP = angleIP;
                    HandrailAngleOP = angleOP;
                    break;
                case CalculateMode.ForHorizontalBalusters:
                    HorizontalBalustersAngleIP = angleIP;
                    HorizontalBalustersAngleOP = angleOP;
                    break;
            }
        }

        private List<double> GetSupportsLengths() => [.. new List<int>() { 37, 38, 39 }
                .Select(i => _railing.Symbol.LookupParameter(FamilyParameterNames.Railings[FamilyName][i])?.AsDouble())
                .OfType<double>()
                .Distinct()];
    }
}
