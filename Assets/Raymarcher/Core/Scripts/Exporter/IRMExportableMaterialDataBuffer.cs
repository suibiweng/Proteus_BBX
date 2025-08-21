namespace Raymarcher
{
    public interface IRMExportableMaterialDataBuffer
    {
        public string ExportableGetUniformValue(in int materialInstanceIndex, in string uniformFieldName);
    }
}