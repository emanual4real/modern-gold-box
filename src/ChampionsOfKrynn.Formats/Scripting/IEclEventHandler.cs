namespace ChampionsOfKrynn.Formats.Scripting;

public interface IEclEventHandler
{
    EclEventResponse? Handle(EclEvent eclEvent, EclSession session);
}
