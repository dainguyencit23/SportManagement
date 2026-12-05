// Sport filter chips from the Stitch design. The value matches Fields.FieldType in the database.
export const SPORTS = [
  { value: 'Football', label: 'Football', icon: 'sports_soccer' },
  { value: 'Badminton', label: 'Badminton', icon: 'sports_tennis' },
  { value: 'Tennis', label: 'Tennis', icon: 'sports_baseball' },
  { value: 'Pickleball', label: 'Pickleball', icon: 'sports_cricket' },
] as const;

export function sportIcon(fieldType: string) {
  const match = SPORTS.find((sport) => fieldType.toLowerCase().includes(sport.value.toLowerCase()));
  return match?.icon ?? 'sports';
}
