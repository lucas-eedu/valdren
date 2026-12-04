namespace Valdren.Shared.Audio;

/// <summary>
/// Um som a tocar: o evento (de <see cref="SoundEvents"/>), o canal e, quando
/// o som é de outra entidade, o id dela. Com <see cref="SourceEntityId"/>
/// nulo, o som não é posicional; com id, toca na posição do boneco.
/// </summary>
/// <param name="EventId">Id do evento.</param>
/// <param name="Channel">Canal do som.</param>
/// <param name="SourceEntityId">Entidade de onde o som sai; nulo para som sem posição.</param>
public readonly record struct SoundCue(string EventId, SoundChannel Channel, int? SourceEntityId);
