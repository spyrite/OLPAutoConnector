using Autodesk.Revit.DB;

namespace OLP.AutoConnector.Customs
{
    public static class BBoxXYZExtensions
    {
        public static XYZ ComputeCentroid(this BoundingBoxXYZ bbox) => Line.CreateBound(bbox.Min, bbox.Max).Evaluate(0.5, true);

        public static XYZ ComputeCentroid(this BoundingBoxXYZ bbox, Transform transform) => Line.CreateBound(bbox.Min, bbox.Max).CreateTransformed(transform).Evaluate(0.5, true);

        public static XYZ GetTransformedMin(this BoundingBoxXYZ bbox) => bbox.Transform.OfPoint(bbox.Min);

        public static XYZ GetTransformedMax(this BoundingBoxXYZ bbox) => bbox.Transform.OfPoint(bbox.Max);
    }
}
