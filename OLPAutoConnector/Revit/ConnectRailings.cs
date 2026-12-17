using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Architecture;
using Autodesk.Revit.UI;
using Autodesk.Revit.UI.Selection;
using OLP.AutoConnector.Customs;
using OLP.AutoConnector.Models;
using OLP.AutoConnector.Resources;
using OLP.AutoConnector.ViewModels;
using OLP.AutoConnector.Views;
using Revit.Async;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Windows.Markup.Localizer;

namespace OLP.AutoConnector.Revit
{
    [Transaction (TransactionMode.Manual)]
    public class ConnectRailings : IExternalCommand
    {
        public static UIApplication UIApp;
        public static UIDocument UIDoc;
        public static Autodesk.Revit.ApplicationServices.Application App;
        public static Document Doc;

        private List<RailingConnectionType> _allowedConnectionTypes;
        
        private FamilyInstance _primaryRailing;
        private FamilyInstance _secondaryRailing;
        private RailingData _upperRailingData;
        private RailingData _lowerRailingData;

        private Dictionary<int, FailureModel> _failureModels;
        private List<string> _supportedFamilyNames;
        private FailuresView _failuresView;
        private FailuresVM _failuresVM;

        public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
        {
            //Инициализация
            UIApp = commandData.Application;
            UIDoc = commandData.Application.ActiveUIDocument;
            App = commandData.Application.Application;
            Doc = commandData.Application.ActiveUIDocument.Document;

            RevitTask.Initialize(UIApp);
            _supportedFamilyNames = [.. FamilyParameterNames.Railings.Keys];
            _failureModels = [];
            _failuresVM = new FailuresVM(Doc, [.. _failureModels.Values ]);
            _failuresView = new FailuresView(_failuresVM);

            int i = 1;
            do
            {
                //Выбор ограждений
                try
                {
                    _primaryRailing = Doc.GetElement(UIDoc.Selection.PickObject(ObjectType.Element, new RailingSelectionFilter(),
                    "Выберите первый экземпляр поддерживаемого плагином семейства ограждения (для отмены нажмите ESC)")) as FamilyInstance;
                }
                catch { return Result.Succeeded; }

                try
                {
                    _secondaryRailing = Doc.GetElement(UIDoc.Selection.PickObject(ObjectType.Element, new RailingSelectionFilter([_primaryRailing.Id]),
                    "Выберите второй экземпляр поддерживаемого плагином семейства ограждения (для отмены нажмите ESC)")) as FamilyInstance;
                }
                catch { return Result.Succeeded; }

                
                //Проверка на поддерживаемость версии семейств
                if (_primaryRailing.GetFamilyVersion() < SupportedFamilyVersions.Railings[_primaryRailing.Symbol.FamilyName]) AddFailureId(0, _primaryRailing.Id);
                if (_secondaryRailing.GetFamilyVersion() < SupportedFamilyVersions.Railings[_secondaryRailing.Symbol.FamilyName]) AddFailureId(0, _primaryRailing.Id);

                //Контрольная точка
                //if (_failureModels.Any()) { new FailuresView(new FailuresVM(Doc, [.. _failureModels.Values])).Show(); return Result.Cancelled; }
                if (CheckPoint(i) == false) if (i > 1) continue; else return Result.Succeeded;

                //Определение вышестоящего и нижестоящего ограждений
                //switch ((_primaryRailing.Location as LocationPoint).Point.Z > (_secondaryRailing.Location as LocationPoint).Point.Z) //v 1.4.0
                switch (_primaryRailing.get_BoundingBox(null).ComputeCentroid().Z > _secondaryRailing.get_BoundingBox(null).ComputeCentroid().Z) // v 1.4.1
                {
                    case true:
                        _upperRailingData = new(_primaryRailing) { RailingPositionZ = RailingPositionZ.Upper };
                        _lowerRailingData = new(_secondaryRailing) { RailingPositionZ = RailingPositionZ.Lower };
                        break;

                    case false:
                        _upperRailingData = new(_secondaryRailing) { RailingPositionZ = RailingPositionZ.Upper };
                        _lowerRailingData = new(_primaryRailing) { RailingPositionZ = RailingPositionZ.Lower };
                        break;
                }

                #region Проверки
                //Проверки геометрии выбранных ограждений
                //Параллельность ограждений
                if (!XYZExtensions.ABS(_upperRailingData.DirX).IsAlmostEqualTo(XYZExtensions.ABS(_lowerRailingData.DirX)))
                {
                    AddFailureId(1, _upperRailingData.Id);
                    AddFailureId(1, _lowerRailingData.Id);
                }

                //Минимальное межосевое расстояние между ограждениями
                RailingData.MinRailingsDistanceY = _upperRailingData.HandrailEndAxisRadius + _lowerRailingData.HandrailEndAxisRadius;

                //Проверка горизонтальных направлений орграждений (должны быть направлены друг на друга) - зарезервировано
                /*if (_upperRailingData.DirX.IsAlmostEqualTo(_lowerRailingData.DirX))
                {
                    AddFailureId(6, _upperRailingData.Id);
                    AddFailureId(6, _lowerRailingData.Id);
                }*/

                //Проверка на зеркальность/незеркальность пары ограждений в пределах одного и того же семейства (оба должны быть либо зеркальными, либо незеркальными)
                if (((_upperRailingData.Mirrored & !_lowerRailingData.Mirrored) || (!_upperRailingData.Mirrored & _lowerRailingData.Mirrored))
                    & _upperRailingData.FamilyName == _lowerRailingData.FamilyName)
                {
                    AddFailureId(8, _upperRailingData.Id);
                    AddFailureId(8, _lowerRailingData.Id);
                }

                //Контрольная точка
                //if (_failureModels.Any()) { new FailuresView(new FailuresVM(Doc, [.. _failureModels.Values])).Show(); return Result.Cancelled; }
                if (CheckPoint(i) == false) if (i > 1) continue; else return Result.Succeeded;

                //Сбор допустимых типов соединений для выбранных ограждений
                _allowedConnectionTypes = [RailingConnectionType.HorizontHorizont];
                if (_upperRailingData.SupportsRight == false) _allowedConnectionTypes.Add(RailingConnectionType.AngleHorizont);
                if (_lowerRailingData.SupportsLeft == false) _allowedConnectionTypes.Add(RailingConnectionType.HorizontAngle);
                if (_upperRailingData.SupportsRight == false & _lowerRailingData.SupportsLeft == false) _allowedConnectionTypes.Add(RailingConnectionType.AngleAngle);
                    

                //Ввод исходных данных
                if (i == 1 || Properties.ConnectRailings.Default.SelectAnymoreWithDialog == true)
                    if (new ConnectRailingsView(new ConnectRailingsVM(ref _upperRailingData, ref _lowerRailingData, _allowedConnectionTypes,
                        _upperRailingData.SupportsRight == false,
                        _lowerRailingData.SupportsLeft == false))
                        .ShowDialog() == false) return Result.Cancelled;

                //Проверка расстояния между поручными
                UpdateAndCheckRailingsDistance();
                //Диаметры поручней
                CheckHandrailDiameter();
                if (Properties.ConnectRailings.Default.ConnectHorizontalBalusters) CheckHorizontalBalustersDiameter();


                //Контрольная точка
                if (CheckPoint(i) == false) if (i > 1) continue; else return Result.Succeeded;

                RailingData.HandrailToConnect = (RailingHandrailToConnect)Properties.ConnectRailings.Default.HandrailToConnect;
                RailingData.ConnectionType = (RailingConnectionType)Properties.ConnectRailings.Default.RailingsConnectionType;
                RailingData.HandrailConnectXFromEdgeSupport = Properties.ConnectRailings.Default.UpperRailingConnectionX;                

                _upperRailingData.ConnectDZFromHandrailTop = Properties.ConnectRailings.Default.UpperRailingConnectionDZ;
                _lowerRailingData.ConnectDZFromHandrailTop = Properties.ConnectRailings.Default.LowerRailingConnectionDZ;

                if (Properties.ConnectRailings.Default.ConnectHorizontalBalusters)
                {
                    RailingData.HorizontalBalustersConnectXFromEdgeSupport = Properties.ConnectRailings.Default.HorizontalBalustersConnectionX1;
                    _upperRailingData.ConnectDZFromHorizontalBalustersTop = Properties.ConnectRailings.Default.UpperHorizontalBalustersConnectionDZ1;
                    _lowerRailingData.ConnectDZFromHorizontalBalustersTop = Properties.ConnectRailings.Default.LowerHorizontalBalustersConnectionDZ1;
                }

                //Ограждения смотрят друг на друга?
                //RailingData.FacingInside = _upperRailingData.DirY.IsCollinearAndCounterTo(_lowerRailingData.DirY, _upperRailingData.HandrailOrigin, _lowerRailingData.HandrailOrigin);
                _upperRailingData.FacingInside = _upperRailingData.DirY.IsFacingPoint(_upperRailingData.HandrailOrigin, _lowerRailingData.HandrailOrigin);
                _lowerRailingData.FacingInside = _lowerRailingData.DirY.IsFacingPoint(_lowerRailingData.HandrailOrigin, _upperRailingData.HandrailOrigin);
                #endregion

                //Определение горизонтальных плоскостей
                switch (RailingData.ConnectionType)
                {
                    case RailingConnectionType.AngleAngle:
                        break;
                    case RailingConnectionType.HorizontAngle:
                        _upperRailingData.SetConnectionXOYPlane();
                        break;
                    case RailingConnectionType.AngleHorizont:
                        _lowerRailingData.SetConnectionXOYPlane();
                        break;
                    case RailingConnectionType.HorizontHorizont:
                        _upperRailingData.SetConnectionXOYPlane();
                        _lowerRailingData.SetConnectionXOYPlane();
                        break;
                }
                

                //Расширение исходных данных, промежуточные вычисления
                ExtendRailingsData();
                RailingData.HandrailConnectAngle = GetConnectionAngle(out RailingData.HandrailConnectAxisDir);
                
                //Вычисления значений заполняемых параметров
                if (_upperRailingData.CalculateData(CalculateMode.ForHandrail, out List<int> failureIds) == false) failureIds.ForEach(id => AddFailureId(id, _upperRailingData.Id));
                if (_lowerRailingData.CalculateData(CalculateMode.ForHandrail, out failureIds) == false) failureIds.ForEach(id => AddFailureId(id, _lowerRailingData.Id));

                //То же самое для горизонтальных связей
                if (Properties.ConnectRailings.Default.ConnectHorizontalBalusters)
                {
                    switch (RailingData.ConnectionType)
                    {
                        case RailingConnectionType.AngleAngle:
                            break;
                        case RailingConnectionType.HorizontAngle:
                            _upperRailingData.SetHorizontalBalustersConnectionXOYPlane();
                            break;
                        case RailingConnectionType.AngleHorizont:
                            _lowerRailingData.SetHorizontalBalustersConnectionXOYPlane();
                            break;
                        case RailingConnectionType.HorizontHorizont:
                            _upperRailingData.SetHorizontalBalustersConnectionXOYPlane();
                            _lowerRailingData.SetHorizontalBalustersConnectionXOYPlane();
                            break;
                    }

                    ExtendHorizontalBalustersData();
                    RailingData.HorizontalBalustersConnectAngle = GetHorizontalBalustersConnectionAngle(out RailingData.HorizontalBalustersConnectAxisDir);
                    if (_upperRailingData.CalculateData(CalculateMode.ForHorizontalBalusters, out failureIds) == false) failureIds.ForEach(id => AddFailureId(id, _upperRailingData.Id));
                    if (_lowerRailingData.CalculateData(CalculateMode.ForHorizontalBalusters, out failureIds) == false) failureIds.ForEach(id => AddFailureId(id, _lowerRailingData.Id));
                }

                //Контрольная точка
                if (CheckPoint(i) == false) if (i > 1) continue; else return Result.Succeeded;

                using (Transaction tx = new(Doc, "OLP: Автосоединение ограждений"))
                {
                    FailureHandlingOptions failureHandlingOptions = tx.GetFailureHandlingOptions();
                    failureHandlingOptions.SetForcedModalHandling(false);
                    failureHandlingOptions.SetDelayedMiniWarnings(false);
                    failureHandlingOptions.SetFailuresPreprocessor(new SupressWarnings());
                    tx.SetFailureHandlingOptions(failureHandlingOptions);

                    tx.Start();

                    _upperRailingData.HandrailEndTypePar?.Set(_upperRailingData.HandrailEndTypeId);
                    _upperRailingData.HandrailEndIsEnabledPar?.Set(1);
                    _upperRailingData.HandrailEndAngleIPPar?.Set(_upperRailingData.HandrailEndAngleIP);
                    _upperRailingData.HandrailEndAngleOPPar?.Set(_upperRailingData.HandrailEndAngleOP);
                    _upperRailingData.HandrailEndLengthPar?.Set(_upperRailingData.HandrailEndLength);
                    _upperRailingData.HandrailEndCapIsEnabledPar?.Set(0);

                    _lowerRailingData.HandrailEndTypePar?.Set(_upperRailingData.HandrailEndTypeId);
                    _lowerRailingData.HandrailEndIsEnabledPar?.Set(1);
                    _lowerRailingData.HandrailEndAngleIPPar?.Set(_lowerRailingData.HandrailEndAngleIP);
                    _lowerRailingData.HandrailEndAngleOPPar?.Set(_lowerRailingData.HandrailEndAngleOP);
                    _lowerRailingData.HandrailEndLengthPar?.Set(_lowerRailingData.HandrailEndLength);
                    _lowerRailingData.HandrailEndCapIsEnabledPar?.Set(0);

                    switch (RailingData.ConnectionType)
                    {
                        case RailingConnectionType.AngleAngle:
                            _upperRailingData.HandrailAngleExtendPar?.Set(_upperRailingData.HandrailAngleExtend);
                            _lowerRailingData.HandrailAngleExtendPar?.Set(_lowerRailingData.HandrailAngleExtend);
                            foreach (Parameter par in _upperRailingData.HandrailEndOtherPars.Where(p => p != null && !p.IsReadOnly)) par.Set(0);
                            foreach (Parameter par in _lowerRailingData.HandrailEndOtherPars.Where(p => p != null && !p.IsReadOnly)) par.Set(0);
                            break;

                        case RailingConnectionType.HorizontAngle:
                            if (_upperRailingData.SupportsRight)
                            {
                                _upperRailingData.HandrailHorizontExtendPar?
                                    .Set(_upperRailingData.HandrailHorizontExtend); //Удлиняем поручень по горизонтали
                                _upperRailingData.EdgeSupportAlignPar
                                    .Set(_upperRailingData.EdgeSupportAlign); //Сохраняем привязку крайних стоек
                            }
                            else
                            {
                                _upperRailingData.HandrailAngleExtendPar?.Set(_upperRailingData.HandrailAngleExtend);
                                _upperRailingData.HandrailHorizontExtendPar?.Set(_upperRailingData.HandrailHorizontExtend);
                            }
                                
                            _upperRailingData.HandrailAngleIPPar?.Set(_upperRailingData.HandrailAngleIP);
                            _upperRailingData.HandrailAngleOPPar?.Set(_upperRailingData.HandrailAngleOP);
                            
                            _lowerRailingData.HandrailAngleExtendPar?.Set(_lowerRailingData.HandrailAngleExtend);
                            foreach (Parameter par in _lowerRailingData.HandrailEndOtherPars.Where(p => p != null && !p.IsReadOnly)) par.Set(0);
                            break;

                        case RailingConnectionType.AngleHorizont:
                            _upperRailingData.HandrailAngleExtendPar?.Set(_upperRailingData.HandrailAngleExtend);
                            foreach (Parameter par in _upperRailingData.HandrailEndOtherPars.Where(p => p != null && !p.IsReadOnly)) par.Set(0);
                            _lowerRailingData.HandrailEndOtherPars.Last()?.Set(0);
                            if (_lowerRailingData.SupportsLeft)
                            {
                                _lowerRailingData.HandrailHorizontExtendPar?
                                    .Set(_lowerRailingData.HandrailHorizontExtend); //Удлиняем поручень по горизонтали
                                _lowerRailingData.EdgeSupportAlignPar
                                    .Set(_lowerRailingData.EdgeSupportAlign); //Сохраняем привязку крайних стоек
                            }
                                
                            else
                            {
                                _lowerRailingData.HandrailAngleExtendPar?.Set(_lowerRailingData.HandrailAngleExtend);
                                _lowerRailingData.HandrailHorizontExtendPar?.Set(_lowerRailingData.HandrailHorizontExtend);
                            }    
                                
                            
                            _lowerRailingData.HandrailAngleIPPar?.Set(_lowerRailingData.HandrailAngleIP);
                            _lowerRailingData.HandrailAngleOPPar?.Set(_lowerRailingData.HandrailAngleOP);
                            
                            break;

                        case RailingConnectionType.HorizontHorizont:
                            _upperRailingData.HandrailEndOtherPars.Last()?.Set(0);
                            _lowerRailingData.HandrailEndOtherPars.Last()?.Set(0);
                            if (_upperRailingData.SupportsRight)
                            {
                                _upperRailingData.HandrailHorizontExtendPar?
                                    .Set(_upperRailingData.HandrailHorizontExtend); //Удлиняем поручень по горизонтали
                                _upperRailingData.EdgeSupportAlignPar
                                    .Set(_upperRailingData.EdgeSupportAlign); //Сохраняем привязку крайних стоек
                            }
                                
                                
                            else 
                            {
                                _upperRailingData.HandrailAngleExtendPar?.Set(_upperRailingData.HandrailAngleExtend);
                                _upperRailingData.HandrailHorizontExtendPar?.Set(_upperRailingData.HandrailHorizontExtend);
                            } 
                                
                            _upperRailingData.HandrailAngleIPPar?.Set(_upperRailingData.HandrailAngleIP);
                            _upperRailingData.HandrailAngleOPPar?.Set(_upperRailingData.HandrailAngleOP);
                            
                            if (_lowerRailingData.SupportsLeft)
                            {
                                _lowerRailingData.HandrailHorizontExtendPar?
                                    .Set(_lowerRailingData.HandrailHorizontExtend); //Удлиняем поручень по горизонтали
                                _lowerRailingData.EdgeSupportAlignPar
                                    .Set(_lowerRailingData.EdgeSupportAlign); //Сохраняем привязку крайних стоек
                            }

                            else
                            {
                                _lowerRailingData.HandrailAngleExtendPar?.Set(_lowerRailingData.HandrailAngleExtend);
                                _lowerRailingData.HandrailHorizontExtendPar?.Set(_lowerRailingData.HandrailHorizontExtend);
                            }
                                
                            _lowerRailingData.HandrailAngleIPPar?.Set(_lowerRailingData.HandrailAngleIP);
                            _lowerRailingData.HandrailAngleOPPar?.Set(_lowerRailingData.HandrailAngleOP);
                            
                            break;
                    }

                    if (Properties.ConnectRailings.Default.ConnectHorizontalBalusters)
                    {
                        _upperRailingData.HorizontalBalustersEndIsEnabledPar?.Set(1);
                        _upperRailingData.HorizontalBalustersEndAngleIPPar?.Set(_upperRailingData.HorizontalBalustersEndAngleIP);
                        _upperRailingData.HorizontalBalustersEndAngleOPPar?.Set(_upperRailingData.HorizontalBalustersEndAngleOP);
                        _upperRailingData.HorizontalBalustersEndLengthPar?.Set(_upperRailingData.HorizontalBalustersEndLength);

                        _lowerRailingData.HorizontalBalustersEndIsEnabledPar?.Set(1);
                        _lowerRailingData.HorizontalBalustersEndAngleIPPar?.Set(_lowerRailingData.HorizontalBalustersEndAngleIP);
                        _lowerRailingData.HorizontalBalustersEndAngleOPPar?.Set(_lowerRailingData.HorizontalBalustersEndAngleOP);
                        _lowerRailingData.HorizontalBalustersEndLengthPar?.Set(_lowerRailingData.HorizontalBalustersEndLength);

                        switch (RailingData.ConnectionType)
                        {
                            case RailingConnectionType.AngleAngle:
                                _upperRailingData.HorizontalBalustersAngleExtendPar?.Set(_upperRailingData.HorizontalBalustersAngleExtend);
                                _lowerRailingData.HorizontalBalustersAngleExtendPar?.Set(_lowerRailingData.HorizontalBalustersAngleExtend);
                                foreach (Parameter par in _upperRailingData.HorizontalBalustersEndOtherPars.Where(p => p != null && !p.IsReadOnly)) par.Set(0);
                                foreach (Parameter par in _lowerRailingData.HorizontalBalustersEndOtherPars.Where(p => p != null && !p.IsReadOnly)) par.Set(0);
                                break;

                            case RailingConnectionType.HorizontAngle:
                                if (_upperRailingData.SupportsRight) _upperRailingData.HorizontalBalustersAngleExtendPar?
                                        .Set(_upperRailingData.HorizontalBalustersHorizontExtend - _upperRailingData.HorizontalBalustersLengthRight);
                                else
                                {
                                    _upperRailingData.HorizontalBalustersAngleExtendPar?.Set(_upperRailingData.HorizontalBalustersAngleExtend);
                                    _upperRailingData.HorizontalBalustersHorizontExtendPar?.Set(_upperRailingData.HorizontalBalustersHorizontExtend);
                                }

                                _upperRailingData.HorizontalBalustersAngleIPPar?.Set(_upperRailingData.HorizontalBalustersAngleIP);
                                _upperRailingData.HorizontalBalustersAngleOPPar?.Set(_upperRailingData.HorizontalBalustersAngleOP);

                                _lowerRailingData.HorizontalBalustersAngleExtendPar?.Set(_lowerRailingData.HorizontalBalustersAngleExtend);
                                //_upperRailingData.HorizontalBalustersEndOtherPars.Last()?.Set(0);
                                foreach (Parameter par in _lowerRailingData.HorizontalBalustersEndOtherPars.Where(p => p != null && !p.IsReadOnly)) par.Set(0);
                                break;

                            case RailingConnectionType.AngleHorizont:
                                _upperRailingData.HorizontalBalustersAngleExtendPar?.Set(_upperRailingData.HorizontalBalustersAngleExtend);
                                foreach (Parameter par in _upperRailingData.HorizontalBalustersEndOtherPars.Where(p => p != null && !p.IsReadOnly)) par.Set(0);
                                //_lowerRailingData.HorizontalBalustersEndOtherPars.Last()?.Set(0);
                                if (_lowerRailingData.SupportsLeft) _lowerRailingData.HorizontalBalustersAngleExtendPar?
                                        .Set(_lowerRailingData.HorizontalBalustersHorizontExtend - _lowerRailingData.HorizontalBalustersLengthLeft);
                                else
                                {
                                    _lowerRailingData.HorizontalBalustersAngleExtendPar?.Set(_lowerRailingData.HorizontalBalustersAngleExtend);
                                    _lowerRailingData.HorizontalBalustersHorizontExtendPar?.Set(_lowerRailingData.HorizontalBalustersHorizontExtend);
                                }

                                _lowerRailingData.HorizontalBalustersAngleIPPar?.Set(_lowerRailingData.HorizontalBalustersAngleIP);
                                _lowerRailingData.HorizontalBalustersAngleOPPar?.Set(_lowerRailingData.HorizontalBalustersAngleOP);

                                break;

                            case RailingConnectionType.HorizontHorizont:
                                //_upperRailingData.HorizontalBalustersEndOtherPars.Last()?.Set(0);
                                //_lowerRailingData.HorizontalBalustersEndOtherPars.Last()?.Set(0);
                                if (_upperRailingData.SupportsRight) _upperRailingData.HorizontalBalustersAngleExtendPar?
                                        .Set(_upperRailingData.HorizontalBalustersHorizontExtend - _upperRailingData.HorizontalBalustersLengthRight);
                                else
                                {
                                    _upperRailingData.HorizontalBalustersAngleExtendPar?.Set(_upperRailingData.HorizontalBalustersAngleExtend);
                                    _upperRailingData.HorizontalBalustersHorizontExtendPar?.Set(_upperRailingData.HorizontalBalustersHorizontExtend);
                                }

                                _upperRailingData.HorizontalBalustersAngleIPPar?.Set(_upperRailingData.HorizontalBalustersAngleIP);
                                _upperRailingData.HorizontalBalustersAngleOPPar?.Set(_upperRailingData.HorizontalBalustersAngleOP);

                                if (_lowerRailingData.SupportsLeft) _lowerRailingData.HorizontalBalustersAngleExtendPar?
                                        .Set(_lowerRailingData.HorizontalBalustersHorizontExtend - _lowerRailingData.HorizontalBalustersLengthLeft);
                                else
                                {
                                    _lowerRailingData.HorizontalBalustersAngleExtendPar?.Set(_lowerRailingData.HorizontalBalustersAngleExtend);
                                    _lowerRailingData.HorizontalBalustersHorizontExtendPar?.Set(_lowerRailingData.HorizontalBalustersHorizontExtend);
                                }

                                _lowerRailingData.HorizontalBalustersAngleIPPar?.Set(_lowerRailingData.HorizontalBalustersAngleIP);
                                _lowerRailingData.HorizontalBalustersAngleOPPar?.Set(_lowerRailingData.HorizontalBalustersAngleOP);

                                break;
                        }


                    }

                    tx.Commit();
                }

                i++;
            }
            while (Properties.ConnectRailings.Default.SelectAnymore == true);

            return Result.Succeeded;
        }

        private void UpdateAndCheckRailingsDistance()
        {
            //Фактическое межосевое расстояние между ограждениями
            Plane.CreateByOriginAndBasis(_upperRailingData.HandrailOrigin, _upperRailingData.DirX, _upperRailingData.DirZ)
            .Project(_lowerRailingData.HandrailOrigin, out _, out RailingData.RailingsDistanceY);

            if (RailingData.RailingsDistanceY < RailingData.MinRailingsDistanceY)
            {
                AddFailureId(2, _upperRailingData.Id);
                AddFailureId(2, _lowerRailingData.Id);
            }
        }

        private void CheckHandrailDiameter()
        {
            if (_upperRailingData.HandrailDiameter != _lowerRailingData.HandrailDiameter)
            {
                AddFailureId(3, _upperRailingData.Id);
                AddFailureId(3, _lowerRailingData.Id);
            }
        }

        private void CheckHorizontalBalustersDiameter()
        {
            if (_upperRailingData.HorizontalBalustersDiameter != _lowerRailingData.HorizontalBalustersDiameter)
            {
                AddFailureId(9, _upperRailingData.Id);
                AddFailureId(9, _lowerRailingData.Id);
            }
        }

        //Метод определеляет плоскости стыка,
        //расстояние от плоскости стыка до начальной/конечной опорной плоскости ограждния,
        //производит выбор заполняемых параметров для ограждений
        private void ExtendRailingsData()
        {
            //Определение вертикальной плоскости стыка
            switch (_upperRailingData.FamilyName)
            {
                case string familyName when familyName == SupportedFamilyNames.StairsRailing1_1 
                    || familyName == SupportedFamilyNames.StairsRailing1_2
                    || familyName == SupportedFamilyNames.StairsRailing1_3:
                    RailingData.HandrailConnectionYOZPlane = Plane.Create(new Frame(_upperRailingData.GetEdgeRailingSupportOrigin(RailingSide.Left, false)
                        - RailingData.HandrailConnectXFromEdgeSupport * _upperRailingData.DirX,
                        _upperRailingData.DirY, _upperRailingData.DirZ, _upperRailingData.DirX));

                    RailingData.HandrailConnectionYOZPlane.ProjectWithToken(_upperRailingData.Origin, out _upperRailingData.HandrailConnectXFromRefPlane);

                    _upperRailingData.InitilizeHandrailParameters(RailingSide.Left);
                    
                    break;

                case string familyName when familyName == SupportedFamilyNames.StairsRailing2_1 
                    || familyName == SupportedFamilyNames.StairsRailing2_2
                    || (familyName == SupportedFamilyNames.StairsRailing2_3 & RailingData.HandrailToConnect == RailingHandrailToConnect.Upper):
                    RailingData.HandrailConnectionYOZPlane = Plane.Create(new Frame(_upperRailingData.GetEdgeRailingSupportOrigin(RailingSide.Right, false)
                        + RailingData.HandrailConnectXFromEdgeSupport * _upperRailingData.DirX,
                        _upperRailingData.DirY, _upperRailingData.DirZ, (_upperRailingData.Mirrored ? -1 : -1) * _upperRailingData.DirX));

                    RailingData.HandrailConnectionYOZPlane.ProjectWithToken(_upperRailingData.Origin + _upperRailingData.StartEndRefDistance * _upperRailingData.DirX
                        , out _upperRailingData.HandrailConnectXFromRefPlane);

                    _upperRailingData.InitilizeHandrailParameters(RailingSide.Right);
                    _upperRailingData.EdgeSupportOrigin = _upperRailingData.SupportsRight == true 
                        ? _upperRailingData.GetEdgeRailingSupportOrigin(RailingSide.Right, true) 
                        : null;
                    break;

                case string familyName when familyName == SupportedFamilyNames.StairsRailing3
                    || (familyName == SupportedFamilyNames.StairsRailing2_3 & RailingData.HandrailToConnect == RailingHandrailToConnect.Lower):
                    RailingData.HandrailConnectionYOZPlane = Plane.Create(new Frame(_upperRailingData.GetEdgeRailingSupportOrigin(RailingSide.Right, false)
                        + RailingData.HandrailConnectXFromEdgeSupport * _upperRailingData.DirX,
                        _upperRailingData.DirY, _upperRailingData.DirZ, /*(_upperRailingData.Mirrored ? 1 : -1) **/ -_upperRailingData.DirX));

                    RailingData.HandrailConnectionYOZPlane.ProjectWithToken(_upperRailingData.Origin + _upperRailingData.StartEndRefDistance * _upperRailingData.DirX
                        , out _upperRailingData.HandrailConnectXFromRefPlane);
                    _upperRailingData.InitilizeHandrailParameters(RailingSide.Right);
                    _upperRailingData.EdgeSupportOrigin = _upperRailingData.SupportsRight == true
                        ? _upperRailingData.GetEdgeRailingSupportOrigin(RailingSide.Right, true)
                        : null;
                    break;
            }

            switch (_lowerRailingData.FamilyName)
            {
                case string familyName when familyName == SupportedFamilyNames.StairsRailing1_1 
                    || familyName == SupportedFamilyNames.StairsRailing1_2
                    || familyName == SupportedFamilyNames.StairsRailing1_3:
                    RailingData.HandrailConnectionYOZPlane.ProjectWithToken(_lowerRailingData.Origin + _lowerRailingData.StartEndRefDistance * _lowerRailingData.DirX
                        , out _lowerRailingData.HandrailConnectXFromRefPlane);

                    //ТЕСТ
                    /*XYZ p0 = _lowerRailingData.Origin;
                    XYZ p1 = _lowerRailingData.Origin + _lowerRailingData.StartEndRefDistance * _lowerRailingData.DirX;
                    Plane railingPlane = Plane.Create(new Frame(_lowerRailingData.Origin, _lowerRailingData.DirX, _lowerRailingData.DirZ, _lowerRailingData.DirY));
                    using (Transaction tx = new(Doc, "OLP test")) { tx.Start(); Doc.Create.NewModelCurve(Line.CreateBound(p0, p1), SketchPlane.Create(Doc, railingPlane)); tx.Commit(); }*/

                    _lowerRailingData.InitilizeHandrailParameters(RailingSide.Right);
                    
                    break;

                case string familyName when familyName == SupportedFamilyNames.StairsRailing2_1
                    || familyName == SupportedFamilyNames.StairsRailing2_2
                    || (familyName == SupportedFamilyNames.StairsRailing2_3 & RailingData.HandrailToConnect == RailingHandrailToConnect.Upper):
                    RailingData.HandrailConnectionYOZPlane.ProjectWithToken(_lowerRailingData.Origin, out _lowerRailingData.HandrailConnectXFromRefPlane);

                    _lowerRailingData.InitilizeHandrailParameters(RailingSide.Left);
                    _lowerRailingData.EdgeSupportOrigin = _lowerRailingData.SupportsLeft == true
                        ? _lowerRailingData.GetEdgeRailingSupportOrigin(RailingSide.Left, true)
                        : null;
                    break;

                case string familyName when familyName == SupportedFamilyNames.StairsRailing3
                    || (familyName == SupportedFamilyNames.StairsRailing2_3 & RailingData.HandrailToConnect == RailingHandrailToConnect.Lower):
                    RailingData.HandrailConnectionYOZPlane.ProjectWithToken(_lowerRailingData.Origin, out _lowerRailingData.HandrailConnectXFromRefPlane);

                    _lowerRailingData.InitilizeHandrailParameters(RailingSide.Left);
                    _lowerRailingData.EdgeSupportOrigin = _lowerRailingData.SupportsLeft == true
                        ? _lowerRailingData.GetEdgeRailingSupportOrigin(RailingSide.Left, true)
                        :null;
                    break;
            } 
        }

        //То же самое, но для горизонтальных связей
        private void ExtendHorizontalBalustersData()
        {
            //Определение вертикальной плоскости стыка
            RailingData.HorizontalBalustersConnectionYOZPlane = Plane.Create(new Frame(_upperRailingData.GetEdgeRailingSupportOrigin(RailingSide.Left, false)
                                                        - RailingData.HorizontalBalustersConnectXFromEdgeSupport * _upperRailingData.DirX,
                                                        _upperRailingData.DirY, _upperRailingData.DirZ, _upperRailingData.DirX));

            RailingData.HorizontalBalustersConnectionYOZPlane.ProjectWithToken(_upperRailingData.Origin, out _upperRailingData.HorizontalBalustersConnectXFromRefPlane);
            _upperRailingData.InitilizeHorizontalBalustersParameters(RailingSide.Left);

            RailingData.HorizontalBalustersConnectionYOZPlane.ProjectWithToken(_lowerRailingData.Origin + _lowerRailingData.StartEndRefDistance * _lowerRailingData.DirX
                                                            , out _lowerRailingData.HorizontalBalustersConnectXFromRefPlane);
            _lowerRailingData.InitilizeHorizontalBalustersParameters(RailingSide.Right);
        }

        //Метод определяет угол наклона оси стыка ограждений
        private double GetConnectionAngle(out XYZ connectionAxisDir)
        {
            XYZ p0 = _lowerRailingData.HandrailOrigin.ProjectOnPlane(RailingData.HandrailConnectionYOZPlane, _lowerRailingData.Angle, _lowerRailingData.DirZ);
            XYZ p1 = _upperRailingData.HandrailOrigin.ProjectOnPlane(RailingData.HandrailConnectionYOZPlane, _upperRailingData.Angle, -_upperRailingData.DirZ);

            switch (RailingData.ConnectionType)
            {
                case RailingConnectionType.AngleAngle:
                    break;
                case RailingConnectionType.HorizontAngle:
                    p1 = p1.ProjectOnPlane(_upperRailingData.HandrailConnectionXOYPlane);
                    break;
                case RailingConnectionType.AngleHorizont:
                    p0 = p0.ProjectOnPlane(_lowerRailingData.HandrailConnectionXOYPlane);
                    break;
                case RailingConnectionType.HorizontHorizont:
                    p0 = p0.ProjectOnPlane(_lowerRailingData.HandrailConnectionXOYPlane);
                    p1 = p1.ProjectOnPlane(_upperRailingData.HandrailConnectionXOYPlane);
                    break;
            }

            connectionAxisDir = Line.CreateBound(p0, p1).Direction;

            //ТЕСТ
            //using (Transaction tx = new(Doc, "OLP test")) { tx.Start(); Doc.Create.NewModelCurve(Line.CreateBound(p0, p1), SketchPlane.Create(Doc, RailingData.HandrailConnectionYOZPlane)); tx.Commit(); }

            return connectionAxisDir.AngleOnPlaneTo(connectionAxisDir.Multiply2(RailingData.HandrailConnectionYOZPlane.XVec.ABS()), RailingData.HandrailConnectionYOZPlane.Normal);
        }

        //То же самое, но для горизонтальных связей
        private double GetHorizontalBalustersConnectionAngle(out XYZ connectionAxisDir)
        {
            XYZ p0 = _lowerRailingData.HorizontalBalustersOrigin.ProjectOnPlane(RailingData.HorizontalBalustersConnectionYOZPlane, _lowerRailingData.Angle, _lowerRailingData.DirZ);
            XYZ p1 = _upperRailingData.HorizontalBalustersOrigin.ProjectOnPlane(RailingData.HorizontalBalustersConnectionYOZPlane, _upperRailingData.Angle, -_upperRailingData.DirZ);

            switch (RailingData.ConnectionType)
            {
                case RailingConnectionType.AngleAngle:
                    break;
                case RailingConnectionType.HorizontAngle:
                    p1 = p1.ProjectOnPlane(_upperRailingData.HorizontalBalustersConnectionXOYPlane);
                    break;
                case RailingConnectionType.AngleHorizont:
                    p0 = p0.ProjectOnPlane(_lowerRailingData.HorizontalBalustersConnectionXOYPlane);
                    break;
                case RailingConnectionType.HorizontHorizont:
                    p0 = p0.ProjectOnPlane(_lowerRailingData.HorizontalBalustersConnectionXOYPlane);
                    p1 = p1.ProjectOnPlane(_upperRailingData.HorizontalBalustersConnectionXOYPlane);
                    break;
            }

            connectionAxisDir = Line.CreateBound(p0, p1).Direction;

            //ТЕСТ
            //using (Transaction tx = new(Doc, "OLP test")) { tx.Start(); Doc.Create.NewModelCurve(Line.CreateBound(p0, p1), SketchPlane.Create(Doc, RailingData.HorizontalBalustersConnectionYOZPlane)); tx.Commit(); }

            return connectionAxisDir.AngleOnPlaneTo(connectionAxisDir.Multiply2(RailingData.HorizontalBalustersConnectionYOZPlane.XVec.ABS()), RailingData.HorizontalBalustersConnectionYOZPlane.Normal);
        }

        //Регистрация ошибки
        private void AddFailureId(int failureKey, ElementId failureId)
        {
            if (!_failureModels.ContainsKey(failureKey))
                switch (failureKey)
                {
                    case 0:
                        _failureModels[failureKey] = new FailureModel(UIDoc, FailureMessages.RailingFamilyVersionNotSupported);
                        break;
                    case 1:
                        _failureModels[failureKey] = new FailureModel(UIDoc, FailureMessages.RailingsNotParallel);
                        break;
                    case 2:
                        _failureModels[failureKey] = new FailureModel(UIDoc, FailureMessages.RailingsTooClose + $"{Math.Round(RailingData.MinRailingsDistanceY*304.8)} мм");
                        break;
                    case 3:
                        _failureModels[failureKey] = new FailureModel(UIDoc, FailureMessages.HandrailDiametersAreDifferent);
                        break;
                    case 4:
                        _failureModels[failureKey] = new FailureModel(UIDoc, FailureMessages.HandrailEndCapIsEnabled);
                        break;
                    case 5:
                        _failureModels[failureKey] = new FailureModel(UIDoc, FailureMessages.NegativeEdgeSupportAlign);
                        break;
                    case 6:
                        _failureModels[failureKey] = new FailureModel(UIDoc, FailureMessages.RailingsMustBeOpposite);
                        break;
                    case 7:
                        _failureModels[failureKey] = new FailureModel(UIDoc, FailureMessages.NegativeHandrailExtend);
                        break;
                    case 8:
                        _failureModels[failureKey] = new FailureModel(UIDoc, FailureMessages.AttemptToConnectMirroredNonMirrored);
                        break;
                    case 9:
                        _failureModels[failureKey] = new FailureModel(UIDoc, FailureMessages.HorizontalBalustersDiametersAreDifferent);
                        break;
                    case 10:
                        _failureModels[failureKey] = new FailureModel(UIDoc, FailureMessages.NegativeHorizontalBalustersExtend);
                        break;
                    case 11:
                        _failureModels[failureKey] = new FailureModel(UIDoc, FailureMessages.OversizeHandrailAngleExtend);
                        break;
                    case 12:
                        _failureModels[failureKey] = new FailureModel(UIDoc, FailureMessages.OversizeHorizontalBalustersAngleExtend);
                        break;
                }

            _failureModels[failureKey].Ids.Add(failureId);
        }

        private bool CheckPoint(int i)
        {
            if (_failureModels.Any())
            {
                _failuresVM.FailureModels = [.. _failureModels.Values];
                _failuresView.DataContext = _failuresVM;
                if (_failuresView.IsLoaded == true & i > 1)
                    _failuresView.Topmost = true;
                else
                    _failuresView.Show();
                return false;
            }
            return true;
        }
    }
}

    
