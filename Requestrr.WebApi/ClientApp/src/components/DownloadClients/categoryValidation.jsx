/**
 * Checks that the profile and root folder saved on a category still exist in the lists loaded from the download client.
 * @param category category from the settings
 * @param profiles profiles loaded from the download client
 * @param paths root folder paths loaded from the download client, as strings
 */
export const isCategoryTargetValid = (category, profiles, paths) => {
  return profiles.some(x => x.id === category.profileId)
    && paths.includes(category.rootFolder);
};
