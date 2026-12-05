namespace WoopBooth;

internal enum ButtonPosition { HautGauche, HautCentre, HautDroite, BasGauche, BasCentre, BasDroite }

internal sealed record ResultButton(bool Visible, string Caption, ButtonPosition Position, int Color)
{
    internal static readonly ResultButton PrintDefault = new(true, "Imprimer", ButtonPosition.BasGauche, unchecked((int)0xff2c5e46));
    internal static readonly ResultButton QrDefault = new(true, "Récupérer par QR", ButtonPosition.BasDroite, unchecked((int)0xffd2f582));

    internal bool IsValid() => !string.IsNullOrWhiteSpace(Caption) && Caption.Length <= 30 && Enum.IsDefined(Position);
}

internal sealed record ResultOptions(ResultButton Print, ResultButton Qr)
{
    internal static readonly ResultOptions Default = new(ResultButton.PrintDefault, ResultButton.QrDefault);

    internal bool IsValid() => Print is not null && Print.IsValid() && Qr is not null && Qr.IsValid() &&
        (!Print.Visible || !Qr.Visible || Print.Position != Qr.Position);
}
